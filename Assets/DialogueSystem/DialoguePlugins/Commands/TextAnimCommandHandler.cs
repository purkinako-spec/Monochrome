using System;
using UnityEngine;
using Runtime.Dialogue.Core;
using Runtime.Dialogue.Logic;

namespace Runtime.Dialogue.Plugins.Commands
{
    [HandlerInfo(
        description: @"セリフ内の指定した文字範囲（またはセリフ全体）に、文字単位のアニメーション演出（波打ち・互い違い・震え・跳ね）を適用するコマンドです。
[textanim:...] と [/textanim] で挟むことで、特定の単語やフレーズだけを動かすことができます。[/textanim] を省略した場合はセリフの最後まで適用されます。",
        usage: @"━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
【基本構文】
[textanim:mode=演出名, amp=振幅, speed=周期速度, phase=位相差, duration=持続時間]テキスト[/textanim]
[textanim:演出名]テキスト[/textanim]

━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
【パラメータ一覧】
・mode     : 【任意】演出の種類（第一引数として [textanim:wave] のように省略記法も可）。
             - wave      : 滑らかな波打ち上下移動（デフォルト）
             - alternate : 1文字おきに逆位相で互い違いに上下（alt でも可）
             - shake     : X/Y方向にランダムに小刻みな震え
             - bounce    : 上方向にピョンピョンと跳ねる動き
・amp      : 【任意】揺れの大きさ（ピクセル単位）。デフォルト: 5.0
・speed    : 【任意】揺れの速さ・周期の倍率。値が大きいほど速く動きます。デフォルト: 6.0
・phase    : 【任意】隣接する文字同士のタイミングのズレ（ラジアン）。
             wave / bounce では波の間隔、alternate では 0 にすると完全に1文字おきの互い違いになります。デフォルト: 0.6
・duration : 【任意】演出の持続時間（秒）。0 以下または省略時はセリフが切り替わるまで永続します。

━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━
【使用例】
・波打ち演出（基本）:
  なんだか[textanim:wave]ふわふわ[/textanim]した気分だなぁ。

・互い違いに上下し続ける演出（phase=0 で完全交互）:
  [textanim:mode=alternate, amp=6, speed=8, phase=0]ピコピコ動くよ！[/textanim]

・恐怖や寒さでの小刻みな震え（3秒間だけ持続）:
  [textanim:mode=shake, amp=3, speed=12, duration=3.0]う、うしろに誰かいる…！[/textanim]

・喜びで跳ねる演出（終了タグ省略で文末まで適用）:
  やったー！[textanim:mode=bounce, amp=8, speed=7]大成功だ！

・ゆっくり大きな波（周期と振幅をカスタム）:
  [textanim:mode=wave, amp=12, speed=2.5, phase=0.4]ゆーったりした波[/textanim]"
    )]
    public class TextAnimCommandHandler : MonoBehaviour, IDialogueCommandHandler
    {
        public string TargetCommandName => "textanim";

        [SerializeField, Tooltip("対象の DialogueViewWindow（未設定時は自動検索）")]
        private DialogueViewWindow dialogueView;

        private TextAnimEndCommandHandler endHandler;
        private DialogueTextAnimator activeAnimator;

        private void OnEnable()
        {
            DialogueViewWindow.OnAnyViewInitialized += HandleViewInitialized;
        }

        private void OnDisable()
        {
            DialogueViewWindow.OnAnyViewInitialized -= HandleViewInitialized;
        }

        private void HandleViewInitialized(DialogueViewWindow view)
        {
            if (activeAnimator != null)
            {
                activeAnimator.ClearAnimations();
                activeAnimator = null;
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

                // 終了タグ [/textanim] 用のハンドラも自動登録
                endHandler = new TextAnimEndCommandHandler(this);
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

        internal DialogueTextAnimator GetOrAddAnimator(DialogueViewWindow view)
        {
            if (view == null || view.BodyText == null) return null;
            var anim = view.BodyText.GetComponent<DialogueTextAnimator>();
            if (anim == null)
            {
                anim = view.BodyText.gameObject.AddComponent<DialogueTextAnimator>();
            }
            return anim;
        }

        private void ApplyStart(DialogueCommand command)
        {
            var view = GetDialogueView();
            if (view == null)
            {
                Debug.LogWarning("[TextAnimCommandHandler] DialogueViewWindow が見つかりません。");
                return;
            }

            var animator = GetOrAddAnimator(view);
            if (animator == null) return;
            activeAnimator = animator;

            string modeStr = command.GetString("mode", command.GetString("default", "wave")).ToLowerInvariant();
            TextAnimMode mode = ParseMode(modeStr);

            float amp = command.GetFloat("amp", 5.0f);
            float speed = command.GetFloat("speed", 6.0f);
            float defaultPhase = (mode == TextAnimMode.Alternate) ? 0.0f : 0.6f;
            float phase = command.GetFloat("phase", defaultPhase);
            float duration = command.GetFloat("duration", 0.0f);

            animator.AddAnimationRange(command.CharacterIndex, -1, mode, amp, speed, phase, duration);
        }

        private static TextAnimMode ParseMode(string modeStr)
        {
            switch (modeStr)
            {
                case "alt":
                case "alternate":
                    return TextAnimMode.Alternate;
                case "shake":
                    return TextAnimMode.Shake;
                case "bounce":
                    return TextAnimMode.Bounce;
                case "wave":
                default:
                    return TextAnimMode.Wave;
            }
        }
    }

    /// <summary>
    /// 終了タグ [/textanim] を処理する内部ハンドラ
    /// </summary>
    internal class TextAnimEndCommandHandler : IDialogueCommandHandler
    {
        public string TargetCommandName => "/textanim";

        private readonly TextAnimCommandHandler owner;

        public TextAnimEndCommandHandler(TextAnimCommandHandler owner)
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

            var animator = owner.GetOrAddAnimator(view);
            animator?.CloseLastAnimationRange(command.CharacterIndex);
        }
    }
}
