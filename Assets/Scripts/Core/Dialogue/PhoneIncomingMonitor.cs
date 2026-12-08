using System.Collections.Generic;
using UnityEngine;
using Runtime.Dialogue.Logic;

namespace Monochrome.Core.Dialogue
{
    /// <summary>
    /// 着信条件を監視し、条件を満たしたタイミングで着信を発火させるマネージャー
    /// </summary>
    public class PhoneIncomingMonitor : MonoBehaviour
    {
        [Header("着信データリスト")]
        [SerializeField] private List<PhoneCallData> callDataList = new List<PhoneCallData>();

        [Header("監視設定")]
        [SerializeField] private float checkInterval = 1.0f;
        [SerializeField] private FlagManager flagManager;

        private HashSet<string> triggeredCallIds = new HashSet<string>();
        private PhoneCallManager callManager;
        private float nextCheckTime;

        private void Awake()
        {
            callManager = PhoneCallManager.Instance;
            if (flagManager == null)
            {
                flagManager = FindFirstObjectByType<FlagManager>();
            }
        }

        private void Update()
        {
            if (Time.time >= nextCheckTime)
            {
                CheckIncomingCalls();
                nextCheckTime = Time.time + checkInterval;
            }
        }

        /// <summary>
        /// 着信条件をチェックし、条件を満たすものがあれば着信を開始する
        /// </summary>
        private void CheckIncomingCalls()
        {
            if (callManager == null || !callManager.CanStartCall())
            {
                return;
            }

            foreach (var data in callDataList)
            {
                if (data == null)
                {
                    Debug.LogWarning("[PhoneIncomingMonitor] null の PhoneCallData が含まれています。");
                    continue;
                }

                if (string.IsNullOrEmpty(data.CallId))
                {
                    Debug.LogWarning("[PhoneIncomingMonitor] CallId が設定されていない PhoneCallData があります。");
                    continue;
                }

                // 既に着信済みの場合はスキップ
                if (triggeredCallIds.Contains(data.CallId))
                {
                    continue;
                }

                // フラグ条件をチェック（全ての条件を満たす必要がある）
                if (flagManager != null && data.Conditions != null)
                {
                    bool allSatisfied = true;
                    foreach (var condition in data.Conditions)
                    {
                        if (!condition.IsSatisfied(flagManager))
                        {
                            allSatisfied = false;
                            break;
                        }
                    }
                    if (!allSatisfied)
                    {
                        continue;
                    }
                }

                // 確率判定（0〜1）
                if (data.Probability < 1f)
                {
                    if (Random.value > data.Probability)
                    {
                        continue;
                    }
                }

                // 着信を開始
                callManager.StartIncomingCall(data);
                triggeredCallIds.Add(data.CallId);
            }
        }

        /// <summary>
        /// 着信済み記録をリセットする（テスト用やリトライ用）
        /// </summary>
        public void ResetTriggeredCall(string callId)
        {
            triggeredCallIds.Remove(callId);
        }

        /// <summary>
        /// 全ての着信済み記録をリセットする
        /// </summary>
        public void ResetAllTriggeredCalls()
        {
            triggeredCallIds.Clear();
        }
    }
}
