using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.UI;
using Runtime.Dialogue.Core;
using Runtime.Dialogue.Logic;
using Runtime.Dialogue.Audio;

namespace Runtime.Dialogue
{
    public class DialogueViewWindow : MonoBehaviour, IDialogueView
    {
        [Header("UI References")]
        [SerializeField] public GameObject windowRoot;
        [SerializeField] private TextMeshProUGUI nameText;
        [SerializeField] private TextMeshProUGUI bodyText;
        [SerializeField] private Transform choiceButtonParent;
        [SerializeField] private Button choiceButtonPrefab;

        [Header("Audio Component")]
        [SerializeField] private DialogueTypewriterAudio typewriterAudio;

        [Header("Settings")]
        [SerializeField] private float typingSpeed = 0.05f;

        [Header("Fonts")]
        [SerializeField] private TMP_FontAsset defaultFont;
        [SerializeField, Tooltip("フォントスタイルを管理するデータベース（未設定時は defaultFont が使用されます）")]
        private DialogueFontDatabase fontDatabase;

        private bool isFontPersistent = false;
        private string currentSpeakerID = "";

        private Coroutine typingCoroutine;
        private string currentFullText;
        private List<DialogueCommand> currentCommands;
        private Action onCompleteCallback;
        private List<Button> activeButtons = new List<Button>();

        public bool IsTyping => typingCoroutine != null;
        public bool IsShowingChoices { get; private set; } = false;
        public TextMeshProUGUI NameText => nameText;
        public TextMeshProUGUI BodyText => bodyText;
        public string CurrentSpeakerID => currentSpeakerID;
        public string CurrentFullText => currentFullText;

        private void Awake()
        {
            if (typewriterAudio == null)
            {
                typewriterAudio = UnityEngine.Object.FindAnyObjectByType<DialogueTypewriterAudio>();
            }

            if (DialogueManager.Instance != null)
            {
                DialogueManager.Instance.RegisterView(this);
            }
            CloseView();
        }

        private void Start()
        {
            // Awakeの実行順序によってDialogueManager.Instanceが未初期化だった場合のフォールバック登録
            if (DialogueManager.Instance != null && DialogueManager.Instance.CurrentView == null)
            {
                DialogueManager.Instance.RegisterView(this);
            }
        }

        /// <summary>
        /// フォントスタイル名（default, horror, robot等）からフォントを適用します。
        /// </summary>
        /// <summary>
        /// 使用するフォントデータベースを動的に変更します（多言語対応・言語切り替え用）。
        /// </summary>
        public void SetFontDatabase(DialogueFontDatabase db)
        {
            fontDatabase = db;
            ResetFont();
        }

        public DialogueFontDatabase FontDatabase => fontDatabase;

        public void SetFontStyle(string styleName, bool persistent = false)
        {
            TMP_FontAsset targetFont = null;
            if (fontDatabase != null)
            {
                targetFont = fontDatabase.GetFont(styleName);
            }
            if (targetFont == null)
            {
                targetFont = defaultFont;
            }
            SetFont(targetFont, persistent);
        }

        /// <summary>
        /// フォントアセットを直接適用します。
        /// </summary>
        public void SetFont(TMP_FontAsset font, bool persistent = false)
        {
            if (bodyText != null && font != null)
            {
                bodyText.font = font;
            }
            isFontPersistent = persistent;
        }

        /// <summary>
        /// 現在の話者またはデフォルトフォントに復帰（リセット）します。
        /// </summary>
        public void ResetFont()
        {
            isFontPersistent = false;
            ApplySpeakerFont(currentSpeakerID);
        }

        /// <summary>
        /// 現在の話者の CharacterProfile に基づいてフォントを適用します。
        /// 永続フラグが立っていない限り、各セリフの開始時に自動呼び出しされます。
        /// </summary>
        public void ApplySpeakerFont(string speakerID)
        {
            currentSpeakerID = speakerID;
            if (isFontPersistent) return;

            string style = "default";
            var portraitHandler = UnityEngine.Object.FindAnyObjectByType<Runtime.Dialogue.Plugins.Portraits.StandardUIPortraitHandler>();
            if (portraitHandler != null && !string.IsNullOrEmpty(speakerID))
            {
                var profile = portraitHandler.FindProfile(speakerID);
                if (profile != null && !string.IsNullOrEmpty(profile.defaultFontStyle))
                {
                    style = profile.defaultFontStyle;
                }
            }

            SetFontStyle(style, false);
        }

        private DialogueTextAnimator textAnimator;
        private DialogueTextScrambler textScrambler;

        public DialogueTextAnimator GetOrAddTextAnimator()
        {
            if (textAnimator == null && bodyText != null)
            {
                textAnimator = bodyText.GetComponent<DialogueTextAnimator>();
                if (textAnimator == null)
                {
                    textAnimator = bodyText.gameObject.AddComponent<DialogueTextAnimator>();
                }
            }
            return textAnimator;
        }

        public DialogueTextScrambler GetOrAddTextScrambler()
        {
            if (textScrambler == null && bodyText != null)
            {
                textScrambler = bodyText.GetComponent<DialogueTextScrambler>();
                if (textScrambler == null)
                {
                    textScrambler = bodyText.gameObject.AddComponent<DialogueTextScrambler>();
                }
            }
            return textScrambler;
        }

        public static event Action<DialogueViewWindow> OnAnyViewInitialized;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnAnyViewInitialized = null;
        }

        public void InitializeView()
        {
            if (windowRoot != null) windowRoot.SetActive(true);
            if (bodyText != null) bodyText.enabled = true;
            if (nameText != null) nameText.enabled = true;

            if (bodyText != null) bodyText.text = string.Empty;
            if (nameText != null) nameText.text = string.Empty;

            var bgImage = windowRoot != null ? windowRoot.GetComponent<UnityEngine.UI.Image>() : null;
            if (bgImage != null) bgImage.enabled = true;

            OnAnyViewInitialized?.Invoke(this);
        }

        public void CloseView()
        {
            isFontPersistent = false;
            if (windowRoot != null) windowRoot.SetActive(false);
            if (bodyText != null) bodyText.enabled = false;
            if (nameText != null) nameText.enabled = false;

            HideChoices();
        }

        public void DisplaySentence(string speakerID, string cleanText, List<DialogueCommand> commands, Action onTypingComplete)
        {
            InitializeView();
            ApplySpeakerFont(speakerID);

            if (nameText != null) nameText.text = speakerID;
            currentFullText = cleanText;
            currentCommands = commands;
            onCompleteCallback = onTypingComplete;

            // 💡 バックログ機能の連携: 会話テキストが表示されるタイミングでログに追加
            if (DialogueLogManager.Instance != null && !string.IsNullOrWhiteSpace(cleanText))
            {
                DialogueLogManager.Instance.AddLog(speakerID, cleanText);
            }

            if (typingCoroutine != null) StopCoroutine(typingCoroutine);
            typingCoroutine = StartCoroutine(TypeTextRoutine());
        }

        public void DisplaySentence(string speakerID, string cleanText, Action onTypingComplete)
        {
            DisplaySentence(speakerID, cleanText, new List<DialogueCommand>(), onTypingComplete);
        }

        private IEnumerator TypeTextRoutine(int startIndex = 0)
        {
            bodyText.text = currentFullText;
            bodyText.maxVisibleCharacters = startIndex;
            bodyText.ForceMeshUpdate();

            typewriterAudio?.ResetCounter();

            if (string.IsNullOrWhiteSpace(currentFullText))
            {
                ExecuteRemainingCommands(false);
                typingCoroutine = null;
                onCompleteCallback?.Invoke();
                yield break;
            }

            int totalVisibleChars = bodyText.textInfo.characterCount;
            int currentVisibleIndex = startIndex;

            while (currentVisibleIndex < totalVisibleChars)
            {
                if (currentCommands != null)
                {
                    foreach (var cmd in currentCommands)
                    {
                        if (cmd != null && !cmd.IsExecuted && cmd.CharacterIndex == currentVisibleIndex)
                        {
                            if (DialogueEventDispatcher.Instance != null)
                            {
                                bool isDone = false;
                                DialogueEventDispatcher.Instance.ExecuteCommand(cmd, () => isDone = true);
                                if (!isDone)
                                {
                                    yield return new WaitUntil(() => isDone);
                                }
                            }
                        }
                    }
                }

                currentVisibleIndex++;
                bodyText.maxVisibleCharacters = currentVisibleIndex;

                typewriterAudio?.OnCharacterTyped();

                yield return new WaitForSeconds(typingSpeed);
            }

            ExecuteRemainingCommands(false);
            typingCoroutine = null;
            onCompleteCallback?.Invoke();
        }

        public void ForceCompleteTyping()
        {
            if (typingCoroutine != null)
            {
                StopCoroutine(typingCoroutine);
                typingCoroutine = null;
            }

            if (bodyText != null) bodyText.maxVisibleCharacters = 99999;

            ExecuteRemainingCommands(true);
            onCompleteCallback?.Invoke();
        }

        /// <summary>
        /// 別の DialogueViewWindow から現在表示中のセリフ・話者名・タイピング進捗をシームレスに引き継ぎます。
        /// Prefab丸ごと交換時の文字欠落やコルーチン二重発火を防止し、タイピング中であれば新ウィンドウでスムーズに継続します。
        /// </summary>
        public void TransferStateFrom(DialogueViewWindow source, bool resumeTyping = true)
        {
            if (source == null) return;

            // ウィンドウ・テキスト表示コンポーネントを確実にアクティブ化（AwakeでのCloseViewを解除）
            if (windowRoot != null) windowRoot.SetActive(true);
            if (bodyText != null) bodyText.enabled = true;
            if (nameText != null) nameText.enabled = true;

            var bgImage = windowRoot != null ? windowRoot.GetComponent<UnityEngine.UI.Image>() : null;
            if (bgImage != null) bgImage.enabled = true;

            currentSpeakerID = source.currentSpeakerID;
            currentFullText = source.currentFullText;
            currentCommands = source.currentCommands;
            onCompleteCallback = source.onCompleteCallback;

            // フォントの適用
            if (fontDatabase == null && source.fontDatabase != null)
            {
                SetFontDatabase(source.fontDatabase);
            }
            ApplySpeakerFont(currentSpeakerID);

            if (nameText != null)
            {
                nameText.text = source.nameText != null && !string.IsNullOrEmpty(source.nameText.text)
                    ? source.nameText.text
                    : (currentSpeakerID ?? "");
                nameText.enabled = !string.IsNullOrEmpty(nameText.text);
            }

            bool wasTyping = source.IsTyping;
            int currentChars = source.bodyText != null ? source.bodyText.maxVisibleCharacters : 0;

            // 元ウィンドウのタイピング中コルーチンを停止
            source.StopAllCoroutines();

            // 既に到達・実行されたコマンドを確実にIsExecuted=trueにして新ウィンドウでの重複実行を防止
            // ※ currentChars と同じ位置のコマンドは「まだ実行中 or これから実行」なので除外する（< で比較）
            if (currentCommands != null)
            {
                foreach (var cmd in currentCommands)
                {
                    if (cmd != null && cmd.CharacterIndex < currentChars)
                    {
                        cmd.IsExecuted = true;
                    }
                }
            }

            if (bodyText != null)
            {
                bodyText.text = currentFullText ?? "";
                bodyText.ForceMeshUpdate();

                if (typingCoroutine != null)
                {
                    StopCoroutine(typingCoroutine);
                    typingCoroutine = null;
                }

                if (resumeTyping && wasTyping && !string.IsNullOrEmpty(currentFullText))
                {
                    // タイピングを中断位置から継続
                    typingCoroutine = StartCoroutine(TypeTextRoutine(currentChars));
                }
                else
                {
                    // タイピング完了状態（全文字表示）
                    bodyText.maxVisibleCharacters = 99999;
                    bodyText.ForceMeshUpdate();
                    onCompleteCallback?.Invoke();
                }
            }
        }

        private void ExecuteRemainingCommands(bool forceComplete)
        {
            if (currentCommands == null) return;

            foreach (var cmd in currentCommands)
            {
                if (cmd != null && !cmd.IsExecuted)
                {
                    if (DialogueEventDispatcher.Instance != null)
                    {
                        if (forceComplete)
                            DialogueEventDispatcher.Instance.ForceCompleteCommand(cmd);
                        else
                            DialogueEventDispatcher.Instance.ExecuteCommand(cmd, null);
                    }
                }
            }
        }

        public void ShowChoices(List<ChoiceData> choices, Action<int> onChoiceSelected)
        {
            HideChoices();
            IsShowingChoices = true;

            for (int i = 0; i < choices.Count; ++i)
            {
                int index = i;
                Button btn = Instantiate(choiceButtonPrefab, choiceButtonParent);

                var btnText = btn.GetComponentInChildren<TextMeshProUGUI>();
                if (btnText != null) btnText.text = choices[i].choiceText;

                btn.onClick.AddListener(() =>
                {
                    DialogueAudioManager.Instance?.PlaySE("choice_select");
                    onChoiceSelected?.Invoke(index);
                });
                activeButtons.Add(btn);
            }
        }

        public void HideChoices()
        {
            IsShowingChoices = false;
            foreach (var btn in activeButtons)
            {
                if (btn != null) Destroy(btn.gameObject);
            }
            activeButtons.Clear();
        }

        public void SetTypingSpeed(float newSpeed)
        {
            typingSpeed = Mathf.Max(0.001f, newSpeed);
        }
    }
}
