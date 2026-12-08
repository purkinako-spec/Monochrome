using System;
using UnityEngine;
using Runtime.Dialogue;
using Runtime.Dialogue.Core;
using Runtime.Dialogue.Logic;
using Monochrome.Core.Character;
using Monochrome.Core.Input;

namespace Monochrome.Core.Dialogue
{
    /// <summary>
    /// 電話の状態を表す列挙型
    /// </summary>
    public enum PhoneCallState
    {
        /// <summary>待機中</summary>
        Idle,
        /// <summary>着信中（着信音再生中）</summary>
        Ringing,
        /// <summary>発信中（相手の応答待ち）</summary>
        Calling,
        /// <summary>通話中（会話進行中）</summary>
        InCall
    }

    /// <summary>
    /// 電話システムの管理クラス（シングルトン）
    /// </summary>
    public class PhoneCallManager : MonoBehaviour
    {
        // シングルトンインスタンス
        private static PhoneCallManager _instance;
        /// <summary>シングルトンインスタンスを取得</summary>
        public static PhoneCallManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    _instance = FindFirstObjectByType<PhoneCallManager>();
                    if (_instance == null)
                    {
                        var go = new GameObject("PhoneCallManager");
                        _instance = go.AddComponent<PhoneCallManager>();
                        DontDestroyOnLoad(go);
                    }
                }
                return _instance;
            }
        }

        /// <summary>インスタンスが存在するかどうか（再生成せずに確認のみ）</summary>
        public static bool HasInstance => _instance != null;

        /// <summary>
        /// ドメインリロード時の静的リセット
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            _instance = null;
        }

        [Header("状態")]
        [SerializeField] private PhoneCallState currentState = PhoneCallState.Idle;
        /// <summary>現在の電話状態</summary>
        public PhoneCallState CurrentState => currentState;

        [Header("現在の着信データ")]
        [SerializeField] private PhoneCallData currentCallData;
        /// <summary>現在処理中の着信データ</summary>
        public PhoneCallData CurrentCallData => currentCallData;

        [Header("入力ロック")]
        [SerializeField] private bool isInputLocked = false;
        /// <summary>電話操作中の入力ロック状態</summary>
        public bool IsInputLocked => isInputLocked;

        // 発信時の会話起動エントリ保持用
        private DialogueLaunchEntry pendingLaunchEntry;

        // イベント定義
        /// <summary>着信開始時のイベント</summary>
        public event Action<PhoneCallData> OnCallRinging;
        /// <summary>発信開始時のイベント</summary>
        public event Action<PhoneCallData> OnCallCalling;
        /// <summary>通話開始時のイベント</summary>
        public event Action<PhoneCallData> OnCallStarted;
        /// <summary>通話終了時のイベント</summary>
        public event Action<PhoneCallData> OnCallEnded;
        /// <summary>入力ロック変更時のイベント</summary>
        public event Action<bool> OnInputLockChanged;

        // サウンド再生用フック
        /// <summary>着信音再生要求</summary>
        public event Action OnPlayRingtone;
        /// <summary>着信音停止要求</summary>
        public event Action OnStopRingtone;
        /// <summary>受話器SE再生要求</summary>
        public event Action OnPlayReceiverSE;

        private void Awake()
        {
            // シングルトンの初期化チェック
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
            DontDestroyOnLoad(gameObject);
        }

        /// <summary>
        /// 着信を開始する
        /// </summary>
        /// <param name="callData">着信データ</param>
        public void StartIncomingCall(PhoneCallData callData)
        {
            if (!CanStartCall())
            {
                Debug.LogWarning("[PhoneCallManager] 現在、着信を開始できません。");
                return;
            }

            currentCallData = callData;
            currentState = PhoneCallState.Ringing;
            SetInputLock(true);
            OnPlayRingtone?.Invoke();
            OnCallRinging?.Invoke(callData);
        }

        /// <summary>
        /// 着信に応答する（ボタン押下時などから呼ばれる）
        /// </summary>
        public void AnswerCall()
        {
            if (currentState != PhoneCallState.Ringing || currentCallData == null)
            {
                Debug.LogWarning("[PhoneCallManager] 応答できる着信がありません。");
                return;
            }

            currentState = PhoneCallState.Calling;
            OnStopRingtone?.Invoke();
            OnPlayReceiverSE?.Invoke();
            // ここで DropDown アニメーションを開始し、完了時に NotifyReceiverDropped() が呼ばれる想定
        }

        /// <summary>
        /// 発信を開始する
        /// </summary>
        /// <param name="launchEntry">会話起動エントリ</param>
        public void StartOutgoingCall(DialogueLaunchEntry launchEntry)
        {
            if (!CanStartCall())
            {
                Debug.LogWarning("[PhoneCallManager] 現在、発信を開始できません。");
                return;
            }

            // PhoneCallData を作成して発信処理を行う（スタブ）
            var callData = ScriptableObject.CreateInstance<PhoneCallData>();
            // 実際の実装では launchEntry からデータを設定
            currentCallData = callData;
            currentState = PhoneCallState.Calling;
            SetInputLock(true);
            OnPlayReceiverSE?.Invoke();
            OnCallCalling?.Invoke(callData);

            // 会話起動エントリを保持（受話器ドロップダウン完了時に使用）
            pendingLaunchEntry = launchEntry;
        }

        /// <summary>
        /// 受話器ドロップダウンアニメーション完了通知を受け取る
        /// </summary>
        public void NotifyReceiverDropped()
        {
            if (currentState == PhoneCallState.Ringing || currentState == PhoneCallState.Calling)
            {
                currentState = PhoneCallState.InCall;
                OnCallStarted?.Invoke(currentCallData);

                // currentCallData から会話を開始
                if (currentCallData != null && DialogueManager.Instance != null)
                {
                    StartDialogueFromCallData(currentCallData);
                }
            }
        }

        /// <summary>
        /// 保持しているエントリから会話を開始する
        /// </summary>
        private async void StartDialogueFromEntry(DialogueLaunchEntry entry)
        {
            if (entry == null) return;

            DialogueContainer container = null;

            // 1. 直接指定コンテナがあれば最優先
            if (entry.directContainer != null)
            {
                container = entry.directContainer;
            }
            // 2. Addressables から非同期ロード
            else if (!string.IsNullOrEmpty(entry.dialogueContainerAddress))
            {
                if (DialogueContainerManager.Instance != null)
                {
                    container = await DialogueContainerManager.Instance.LoadContainerAsync(entry.dialogueContainerAddress);
                }
                else
                {
                    Debug.LogWarning($"[PhoneCallManager] DialogueContainerManager が見つかりません。Address: {entry.dialogueContainerAddress}");
                }
            }

            if (container == null)
            {
                Debug.LogWarning($"[PhoneCallManager] 会話コンテナが見つかりません。Entry ID: {entry.id}, Address: {entry.dialogueContainerAddress}");
                EndCall();
                return;
            }

            // プレイヤーの操作を会話ロック
            if (PlayerController2D.LocalPlayer != null)
            {
                PlayerController2D.LocalPlayer.BlockState.AddBlocker(ActionBlocker.Dialogue);
            }

            Action onDialogueFinished = () =>
            {
                if (PlayerController2D.LocalPlayer != null)
                {
                    PlayerController2D.LocalPlayer.BlockState.RemoveBlocker(ActionBlocker.Dialogue);
                }

                if (entry.autoUnloadOnEnd && !string.IsNullOrEmpty(entry.dialogueContainerAddress))
                {
                    DialogueContainerManager.Instance?.UnloadContainer(entry.dialogueContainerAddress);
                }

                Debug.Log($"[PhoneCallManager] 会話が終了しました: {entry.id}");
                EndCall();
            };

            DialogueManager.Instance.StartDialogue(container, gameObject, onDialogueFinished);
        }

        /// <summary>
        /// 着信データから会話を開始する
        /// </summary>
        private async void StartDialogueFromCallData(PhoneCallData callData)
        {
            if (callData == null) return;

            DialogueContainer container = null;

            // 1. 直接指定コンテナがあれば最優先
            if (callData.DirectContainer != null)
            {
                container = callData.DirectContainer;
            }
            // 2. Addressables から非同期ロード
            else if (!string.IsNullOrEmpty(callData.DialogueContainerAddress))
            {
                if (DialogueContainerManager.Instance != null)
                {
                    container = await DialogueContainerManager.Instance.LoadContainerAsync(callData.DialogueContainerAddress);
                }
                else
                {
                    Debug.LogWarning($"[PhoneCallManager] DialogueContainerManager が見つかりません。Address: {callData.DialogueContainerAddress}");
                }
            }

            if (container == null)
            {
                Debug.LogWarning($"[PhoneCallManager] 会話コンテナが見つかりません。CallData: {callData.name}, Address: {callData.DialogueContainerAddress}");
                EndCall();
                return;
            }

            // プレイヤーの操作を会話ロック
            if (PlayerController2D.LocalPlayer != null)
            {
                PlayerController2D.LocalPlayer.BlockState.AddBlocker(ActionBlocker.Dialogue);
            }

            Action onDialogueFinished = () =>
            {
                if (PlayerController2D.LocalPlayer != null)
                {
                    PlayerController2D.LocalPlayer.BlockState.RemoveBlocker(ActionBlocker.Dialogue);
                }

                if (!string.IsNullOrEmpty(callData.DialogueContainerAddress))
                {
                    DialogueContainerManager.Instance?.UnloadContainer(callData.DialogueContainerAddress);
                }

                Debug.Log($"[PhoneCallManager] 会話が終了しました: {callData.name}");
                EndCall();
            };

            DialogueManager.Instance.StartDialogue(container, gameObject, onDialogueFinished);
        }

        /// <summary>
        /// 通話を終了する
        /// </summary>
        public void EndCall()
        {
            if (currentState == PhoneCallState.Idle || currentCallData == null)
            {
                return;
            }

            var endedCallData = currentCallData;
            currentState = PhoneCallState.Idle;
            currentCallData = null;
            SetInputLock(false);
            OnCallEnded?.Invoke(endedCallData);
        }

        /// <summary>
        /// 着信/発信を開始可能か判定する
        /// </summary>
        /// <returns>開始可能なら true</returns>
        public bool CanStartCall()
        {
            return currentState == PhoneCallState.Idle;
        }

        /// <summary>
        /// 入力ロック状態を設定する
        /// </summary>
        /// <param name="locked">ロックするかどうか</param>
        private void SetInputLock(bool locked)
        {
            if (isInputLocked != locked)
            {
                isInputLocked = locked;
                OnInputLockChanged?.Invoke(isInputLocked);
            }
        }
    }
}
