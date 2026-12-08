using System;
using UnityEngine;
using UnityEngine.UI;

namespace Monochrome.Core.Dialogue
{
    /// <summary>
    /// 受話器のボタン操作とアニメーションを管理するコントローラー
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class PhoneReceiverController : MonoBehaviour
    {
        [Header("受話器ボタン")]
        [SerializeField] private Button receiverButton;

        [Header("ケーブル画像")]
        [SerializeField] private Image cableImage;

        [Header("アニメーターパラメータ名")]
        [SerializeField] private string notifyTriggerName = "Notify";
        [SerializeField] private string dropDownTriggerName = "DropDown";
        [SerializeField] private string retractTriggerName = "Retract";

        private Animator animator;
        private PhoneCallManager callManager;

        private void Awake()
        {
            animator = GetComponent<Animator>();
            callManager = PhoneCallManager.Instance;

            if (receiverButton != null)
            {
                receiverButton.onClick.AddListener(OnReceiverButtonPressed);
                receiverButton.interactable = false;
            }

            if (cableImage != null)
            {
                cableImage.raycastTarget = false;
            }
        }

        private void OnEnable()
        {
            if (callManager != null)
            {
                callManager.OnCallRinging += HandleCallRinging;
                callManager.OnCallCalling += HandleCallCalling;
                callManager.OnCallEnded += HandleCallEnded;
            }
        }

        private void OnDisable()
        {
            if (callManager != null)
            {
                callManager.OnCallRinging -= HandleCallRinging;
                callManager.OnCallCalling -= HandleCallCalling;
                callManager.OnCallEnded -= HandleCallEnded;
            }
        }

        /// <summary>
        /// 着信時の処理：Notifyトリガー再生＆ボタン有効化
        /// </summary>
        private void HandleCallRinging(PhoneCallData callData)
        {
            if (animator != null)
            {
                animator.SetTrigger(notifyTriggerName);
            }
            if (receiverButton != null)
            {
                receiverButton.interactable = true;
            }
        }

        /// <summary>
        /// 発信時の処理：DropDownトリガー再生＆ボタン無効化
        /// </summary>
        private void HandleCallCalling(PhoneCallData callData)
        {
            if (animator != null)
            {
                animator.SetTrigger(dropDownTriggerName);
            }
            if (receiverButton != null)
            {
                receiverButton.interactable = false;
            }
        }

        /// <summary>
        /// 通話終了時の処理：Retractトリガー再生
        /// </summary>
        private void HandleCallEnded(PhoneCallData callData)
        {
            if (animator != null)
            {
                animator.SetTrigger(retractTriggerName);
            }
            if (receiverButton != null)
            {
                receiverButton.interactable = false;
            }
        }

        /// <summary>
        /// 受話器ボタン押下時の処理
        /// </summary>
        private void OnReceiverButtonPressed()
        {
            if (callManager.CurrentState == PhoneCallState.Ringing)
            {
                callManager.AnswerCall();
                // DropDown アニメーションを再生
                if (animator != null)
                {
                    animator.SetTrigger(dropDownTriggerName);
                }
                if (receiverButton != null)
                {
                    receiverButton.interactable = false;
                }
            }
        }

        /// <summary>
        /// DropDown アニメーション完了時にアニメーションイベントから呼ばれる
        /// </summary>
        public void OnDropDownAnimationComplete()
        {
            callManager.NotifyReceiverDropped();
        }
    }
}
