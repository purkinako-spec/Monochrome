using System;
using UnityEngine;
using Runtime.Dialogue.Core;
using Runtime.Dialogue.Logic;

namespace Runtime.Dialogue.Plugins.Commands
{
    [HandlerInfo(
        description: @"セリフ内の指定した文字範囲（またはセリフ全体）を、一時的にランダムな数字や記号に変化させてから元の文字へ確定させるデコード／文字化け演出コマンドです。
[scramble:...] と [/scramble] で挟むことで、特定の単語やフレーズだけに適用できます。[/scramble] を省略した場合はセリフの最後まで適用されます。",
        usage: @"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
【基本構文】
[scramble:duration=確定時間, speed=切替速度, chars=文字種, sequential=順次確定]テキスト[/scramble]
[scramble:文字種]テキスト[/scramble]

━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
【パラメータ一覧】
・duration   : 【任意】すべての文字が元の文字に確定するまでの時間（秒）。デフォルト: 1.0
・speed      : 【任意】ランダム文字が切り替わる速さ（1秒あたりの更新回数）。デフォルト: 20.0
・chars      : 【任意】ランダム表示に使う文字セット（第一引数として [scramble:number] のように省略記法も可）。
               - all    : 数字・記号・英字のミックス（デフォルト）
               - number : 数字のみ（num でも可）
               - symbol : 記号のみ
               - binary : 0 と 1 のみ
・sequential : 【任意】true の場合、左から順番に1文字ずつ確定します。false の場合は duration 経過後に一斉に確定します。デフォルト: true

━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
【使用例】
・基本のデコード演出（左から順番に1秒かけて確定）:
  ターゲットの名前は [scramble]コードネーム・ゼロ[/scramble] だ。

・数字だけのカウント／解析演出:
  アクセスコード [scramble:chars=number, duration=1.5, speed=25]849201[/scramble] を入力した。

・記号だけで不気味なノイズ演出（一斉に確定）:
  [scramble:chars=symbol, duration=1.2, sequential=false]ここには誰もいない[/scramble]…はずだった。

・0と1のバイナリデータ風演出（終了タグ省略で文末まで適用）:
  システム解析中… [scramble:binary]データ復元完了。"
    )]
    public class ScrambleCommandHandler : MonoBehaviour, IDialogueCommandHandler
    {
        public string TargetCommandName => "scramble";

        [SerializeField, Tooltip("対象の DialogueViewWindow（未設定時は自動検索）")]
        private DialogueViewWindow dialogueView;

        private ScrambleEndCommandHandler endHandler;
        private DialogueTextScrambler activeScrambler;

        private void OnEnable()
        {
            DialogueViewWindow.OnAnyViewInitialized += HandleViewInitialized;
            DialogueViewWindow.OnAnyTypingForceCompleted += HandleTypingForceCompleted;
        }

        private void OnDisable()
        {
            DialogueViewWindow.OnAnyViewInitialized -= HandleViewInitialized;
            DialogueViewWindow.OnAnyTypingForceCompleted -= HandleTypingForceCompleted;
        }

        private void HandleViewInitialized(DialogueViewWindow view)
        {
            if (activeScrambler != null)
            {
                activeScrambler.ClearScrambles();
                activeScrambler = null;
            }
        }

        private void HandleTypingForceCompleted(DialogueViewWindow view)
        {
            if (activeScrambler != null)
            {
                activeScrambler.ResolveAllScrambles();
                activeScrambler = null;
            }
        }

        private void Start()
        {
            if (dialogueView == null)
            {
                dialogueView = UnityEngine.Object.FindAnyObjectByType<DialogueViewWindow>();
            }

            if (DialogueEventDispatcher.Instance != null)
            {
                DialogueEventDispatcher.Instance.RegisterHandler(this);

                // 終了タグ [/scramble] 用のハンドラも自動登録
                endHandler = new ScrambleEndCommandHandler(this);
                DialogueEventDispatcher.Instance.RegisterHandler(endHandler);
            }
        }

        public void Execute(DialogueCommand command, Action onComplete)
        {
            ApplyStart(command);
            onComplete?.Invoke();
        }

        public void ForceComplete(DialogueCommand command)
        {
            ApplyStart(command);
        }

        internal DialogueViewWindow GetDialogueView()
        {
            if (dialogueView == null)
            {
                dialogueView = UnityEngine.Object.FindAnyObjectByType<DialogueViewWindow>();
            }
            return dialogueView;
        }

        internal DialogueTextScrambler GetOrAddScrambler(DialogueViewWindow view)
        {
            if (view == null || view.BodyText == null) return null;
            var scrambler = view.BodyText.GetComponent<DialogueTextScrambler>();
            if (scrambler == null)
            {
                scrambler = view.BodyText.gameObject.AddComponent<DialogueTextScrambler>();
            }
            return scrambler;
        }

        private void ApplyStart(DialogueCommand command)
        {
            var view = GetDialogueView();
            if (view == null)
            {
                Debug.LogWarning("[ScrambleCommandHandler] DialogueViewWindow が見つかりません。");
                return;
            }

            var scrambler = GetOrAddScrambler(view);
            if (scrambler == null) return;
            activeScrambler = scrambler;

            string charsStr = command.GetString("chars", command.GetString("charset", command.GetString("default", "all"))).ToLowerInvariant();
            ScrambleCharset charset = ParseCharset(charsStr);

            float duration = command.GetFloat("duration", 1.0f);
            float speed = command.GetFloat("speed", 20.0f);
            bool sequential = !command.GetString("sequential", "true").Equals("false", StringComparison.OrdinalIgnoreCase);

            scrambler.AddScrambleRange(command.CharacterIndex, -1, duration, speed, charset, sequential);
        }

        private static ScrambleCharset ParseCharset(string charsStr)
        {
            switch (charsStr)
            {
                case "num":
                case "number":
                    return ScrambleCharset.Number;
                case "symbol":
                    return ScrambleCharset.Symbol;
                case "binary":
                    return ScrambleCharset.Binary;
                case "all":
                default:
                    return ScrambleCharset.All;
            }
        }
    }

    /// <summary>
    /// 終了タグ [/scramble] を処理する内部ハンドラ
    /// </summary>
    internal class ScrambleEndCommandHandler : IDialogueCommandHandler
    {
        public string TargetCommandName => "/scramble";

        private readonly ScrambleCommandHandler owner;

        public ScrambleEndCommandHandler(ScrambleCommandHandler owner)
        {
            this.owner = owner;
        }

        public void Execute(DialogueCommand command, Action onComplete)
        {
            ApplyEnd(command);
            onComplete?.Invoke();
        }

        public void ForceComplete(DialogueCommand command)
        {
            ApplyEnd(command);
        }

        private void ApplyEnd(DialogueCommand command)
        {
            var view = owner.GetDialogueView();
            if (view == null) return;

            var scrambler = owner.GetOrAddScrambler(view);
            scrambler?.CloseLastScrambleRange(command.CharacterIndex);
        }
    }
}
