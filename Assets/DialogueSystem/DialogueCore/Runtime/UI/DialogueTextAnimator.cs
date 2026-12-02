using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace Runtime.Dialogue
{
    public enum TextAnimMode
    {
        Wave,       // 波打ち（サイン波で滑らかに上下）
        Alternate,  // 互い違い（1文字おきに逆位相で上下）
        Shake,      // 震え（X/Y方向にランダム振動）
        Bounce      // 跳ね（上方向にピョンピョン跳ねる）
    }

    /// <summary>
    /// TextMeshProUGUI の文字単位の頂点アニメーション（波打ち・互い違い・震え・跳ね）を制御するコンポーネント
    /// </summary>
    [RequireComponent(typeof(TextMeshProUGUI))]
    public class DialogueTextAnimator : MonoBehaviour
    {
        private class AnimRange
        {
            public int StartIndex;
            public int EndIndex; // -1 の場合はテキスト末尾まで
            public TextAnimMode Mode;
            public float Amplitude;
            public float Speed;
            public float Phase;
            public float Duration; // 0以下で無制限
            public float StartTime;
        }

        private TextMeshProUGUI targetText;
        private readonly List<AnimRange> activeRanges = new List<AnimRange>();

        private void Awake()
        {
            targetText = GetComponent<TextMeshProUGUI>();
        }

        /// <summary>
        /// 登録されているすべての文字アニメーションをクリアします。
        /// </summary>
        public void ClearAnimations()
        {
            activeRanges.Clear();
        }

        /// <summary>
        /// 指定した文字インデックス範囲にアニメーションを追加します。
        /// </summary>
        public void AddAnimationRange(int startIndex, int endIndex, TextAnimMode mode, float amplitude, float speed, float phase, float duration)
        {
            activeRanges.Add(new AnimRange
            {
                StartIndex = startIndex,
                EndIndex = endIndex,
                Mode = mode,
                Amplitude = amplitude,
                Speed = speed,
                Phase = phase,
                Duration = duration,
                StartTime = Time.unscaledTime
            });
        }

        /// <summary>
        /// 最後に開かれた（EndIndex == -1 の）アニメーション範囲を閉じます。
        /// </summary>
        public void CloseLastAnimationRange(int endIndex)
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

        private void LateUpdate()
        {
            if (targetText == null || !targetText.enabled || activeRanges.Count == 0) return;
            if (string.IsNullOrEmpty(targetText.text)) return;

            float now = Time.unscaledTime;

            // 期限切れのアニメーションを除外しつつ、有効なものがあるか確認
            bool hasActive = false;
            for (int i = activeRanges.Count - 1; i >= 0; i--)
            {
                var r = activeRanges[i];
                if (r.Duration > 0f && (now - r.StartTime) >= r.Duration)
                {
                    activeRanges.RemoveAt(i);
                }
                else
                {
                    hasActive = true;
                }
            }

            if (!hasActive)
            {
                targetText.ForceMeshUpdate();
                return;
            }

            // ベースメッシュを最新状態（maxVisibleCharacters反映済み）に更新
            targetText.ForceMeshUpdate();

            TMP_TextInfo textInfo = targetText.textInfo;
            int charCount = textInfo.characterCount;
            if (charCount == 0) return;

            for (int i = 0; i < charCount; i++)
            {
                TMP_CharacterInfo charInfo = textInfo.characterInfo[i];
                if (!charInfo.isVisible) continue;

                Vector3 totalOffset = Vector3.zero;
                bool modified = false;

                for (int rIdx = 0; rIdx < activeRanges.Count; rIdx++)
                {
                    var range = activeRanges[rIdx];
                    int end = range.EndIndex < 0 ? charCount : range.EndIndex;
                    if (i < range.StartIndex || i >= end) continue;

                    float elapsed = now - range.StartTime;
                    totalOffset += CalculateOffset(range, i - range.StartIndex, elapsed);
                    modified = true;
                }

                if (!modified) continue;

                int materialIndex = charInfo.materialReferenceIndex;
                int vertexIndex = charInfo.vertexIndex;
                Vector3[] vertices = textInfo.meshInfo[materialIndex].vertices;

                vertices[vertexIndex + 0] += totalOffset;
                vertices[vertexIndex + 1] += totalOffset;
                vertices[vertexIndex + 2] += totalOffset;
                vertices[vertexIndex + 3] += totalOffset;
            }

            // 変更した頂点データをメッシュに反映
            targetText.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
        }

        private static Vector3 CalculateOffset(AnimRange range, int localCharIndex, float elapsed)
        {
            switch (range.Mode)
            {
                case TextAnimMode.Wave:
                {
                    float y = Mathf.Sin(elapsed * range.Speed + localCharIndex * range.Phase) * range.Amplitude;
                    return new Vector3(0f, y, 0f);
                }
                case TextAnimMode.Alternate:
                {
                    // 偶数文字と奇数文字で位相を π（180度）ずらして互い違いに上下させる
                    float altPhase = (localCharIndex % 2 == 0) ? 0f : Mathf.PI;
                    float y = Mathf.Sin(elapsed * range.Speed + altPhase + localCharIndex * range.Phase) * range.Amplitude;
                    return new Vector3(0f, y, 0f);
                }
                case TextAnimMode.Bounce:
                {
                    float y = Mathf.Abs(Mathf.Sin(elapsed * range.Speed + localCharIndex * range.Phase)) * range.Amplitude;
                    return new Vector3(0f, y, 0f);
                }
                case TextAnimMode.Shake:
                {
                    // 時間と文字インデックスから擬似ランダムな振動を生成
                    float step = Mathf.Floor(elapsed * range.Speed * 4f);
                    float seedX = Mathf.Sin(step * 12.9898f + localCharIndex * 78.233f) * 43758.5453f;
                    float seedY = Mathf.Sin(step * 93.9898f + localCharIndex * 67.345f) * 23421.6312f;
                    float rx = ((seedX - Mathf.Floor(seedX)) * 2f - 1f) * range.Amplitude;
                    float ry = ((seedY - Mathf.Floor(seedY)) * 2f - 1f) * range.Amplitude;
                    return new Vector3(rx, ry, 0f);
                }
                default:
                    return Vector3.zero;
            }
        }
    }
}
