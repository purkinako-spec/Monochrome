using System.Collections.Generic;
using System.Text;
using UnityEngine;
using TMPro;

namespace Runtime.Dialogue
{
    public enum ScrambleCharset
    {
        All,    // 数字・記号・英字
        Number, // 数字のみ
        Symbol, // 記号のみ
        Binary  // 0と1のみ
    }

    /// <summary>
    /// TextMeshProUGUI の指定範囲の文字をランダムな数字や記号に変化させてから元の文字へ確定させるコンポーネント
    /// </summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
    public class DialogueTextScrambler : MonoBehaviour
    {
        private class ScrambleRange
        {
            public int StartIndex;
            public int EndIndex; // -1 の場合はテキスト末尾まで
            public float Duration;
            public float Speed;
            public ScrambleCharset Charset;
            public bool Sequential;
            public float StartTime;
        }

        private const string CharsAll = "0123456789!@#$%^&*?+-=/<>ABCDEFGHIJKLMNOPQRSTUVWXYZ";
        private const string CharsNumber = "0123456789";
        private const string CharsSymbol = "!@#$%^&*?+-=/<>~:;[]{}";
        private const string CharsBinary = "01";

        private TextMeshProUGUI targetText;
        private readonly List<ScrambleRange> activeRanges = new List<ScrambleRange>();
        private string originalText = string.Empty;
        private int[] charToStringIndex;
        private int cachedCharCount = -1;

        private void Awake()
        {
            targetText = GetComponent<TextMeshProUGUI>();
        }

        /// <summary>
        /// 実行中のスクランブルを即座に完了し、元のテキストを復元します。
        /// </summary>
        public void ResolveAllScrambles()
        {
            if (targetText != null && !string.IsNullOrEmpty(originalText) && targetText.text != originalText)
            {
                targetText.text = originalText;
            }
            ClearScrambles();
        }

        /// <summary>
        /// 登録されているスクランブル演出をすべてクリアします。
        /// </summary>
        public void ClearScrambles()
        {
            activeRanges.Clear();
            originalText = string.Empty;
            charToStringIndex = null;
            cachedCharCount = -1;
        }

        /// <summary>
        /// 指定した文字インデックス範囲にスクランブル演出を追加します。
        /// </summary>
        public void AddScrambleRange(int startIndex, int endIndex, float duration, float speed, ScrambleCharset charset, bool sequential)
        {
            if (targetText != null && string.IsNullOrEmpty(originalText) && !string.IsNullOrEmpty(targetText.text))
            {
                CaptureOriginalText();
            }

            activeRanges.Add(new ScrambleRange
            {
                StartIndex = startIndex,
                EndIndex = endIndex,
                Duration = Mathf.Max(0.05f, duration),
                Speed = Mathf.Max(1f, speed),
                Charset = charset,
                Sequential = sequential,
                StartTime = Time.unscaledTime
            });
        }

        /// <summary>
        /// 最後に開かれた（EndIndex == -1 の）スクランブル範囲を閉じます。
        /// </summary>
        public void CloseLastScrambleRange(int endIndex)
        {
            for (int i = activeRanges.Count - 1; i >= 0; i--)
            {
                if (activeRanges[i].EndIndex < 0)
                {
                    activeRanges[i].EndIndex = endIndex;
                    return;
                }
            }
        }

        private void CaptureOriginalText()
        {
            originalText = targetText.text;
            targetText.ForceMeshUpdate();
            TMP_TextInfo info = targetText.textInfo;
            cachedCharCount = info.characterCount;
            charToStringIndex = new int[cachedCharCount];
            for (int i = 0; i < cachedCharCount; i++)
            {
                charToStringIndex[i] = info.characterInfo[i].index;
            }
        }

        private void LateUpdate()
        {
            if (targetText == null || !targetText.enabled || activeRanges.Count == 0) return;
            if (string.IsNullOrEmpty(originalText))
            {
                if (string.IsNullOrEmpty(targetText.text)) return;
                CaptureOriginalText();
            }

            float now = Time.unscaledTime;
            bool anyActive = false;

            for (int i = activeRanges.Count - 1; i >= 0; i--)
            {
                if ((now - activeRanges[i].StartTime) >= activeRanges[i].Duration)
                {
                    activeRanges.RemoveAt(i);
                }
                else
                {
                    anyActive = true;
                }
            }

            if (!anyActive)
            {
                // すべて確定したら元のテキストに戻す
                if (targetText.text != originalText)
                {
                    targetText.text = originalText;
                }
                return;
            }

            StringBuilder sb = new StringBuilder(originalText);

            for (int i = 0; i < cachedCharCount; i++)
            {
                int strIdx = charToStringIndex[i];
                if (strIdx < 0 || strIdx >= sb.Length) continue;
                if (char.IsWhiteSpace(sb[strIdx])) continue;

                for (int rIdx = 0; rIdx < activeRanges.Count; rIdx++)
                {
                    var range = activeRanges[rIdx];
                    int end = range.EndIndex < 0 ? cachedCharCount : range.EndIndex;
                    if (i < range.StartIndex || i >= end) continue;

                    float elapsed = now - range.StartTime;
                    float progress = Mathf.Clamp01(elapsed / range.Duration);

                    bool isResolved = false;
                    if (range.Sequential)
                    {
                        int totalLen = Mathf.Max(1, end - range.StartIndex);
                        float charThreshold = (float)(i - range.StartIndex + 1) / totalLen;
                        isResolved = progress >= charThreshold;
                    }
                    else
                    {
                        isResolved = progress >= 1.0f;
                    }

                    if (!isResolved)
                    {
                        string pool = GetCharsetPool(range.Charset);
                        int step = Mathf.FloorToInt(elapsed * range.Speed);
                        int hash = Mathf.Abs((step * 73856093) ^ (i * 19349663) ^ (rIdx * 83492791));
                        sb[strIdx] = pool[hash % pool.Length];
                    }
                }
            }

            targetText.text = sb.ToString();
        }

        private static string GetCharsetPool(ScrambleCharset charset)
        {
            switch (charset)
            {
                case ScrambleCharset.Number: return CharsNumber;
                case ScrambleCharset.Symbol: return CharsSymbol;
                case ScrambleCharset.Binary: return CharsBinary;
                case ScrambleCharset.All:
                default: return CharsAll;
            }
        }
    }
}
