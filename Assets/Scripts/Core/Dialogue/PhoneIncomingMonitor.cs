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
        [SerializeField] private List<PhoneCallEntry> callEntries = new List<PhoneCallEntry>();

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

            foreach (var entry in callEntries)
            {
                if (string.IsNullOrEmpty(entry.CallId))
                {
                    Debug.LogWarning("[PhoneIncomingMonitor] CallId が設定されていないエントリがあります。");
                    continue;
                }

                // 既に着信済みの場合はスキップ
                if (triggeredCallIds.Contains(entry.CallId))
                {
                    continue;
                }

                // フラグ条件をチェック
                if (entry.Condition != null && flagManager != null)
                {
                    if (!entry.Condition.IsSatisfied(flagManager))
                    {
                        continue;
                    }
                }

                // 着信データが設定されているかチェック
                if (entry.CallData == null)
                {
                    Debug.LogWarning($"[PhoneIncomingMonitor] CallId: {entry.CallId} に PhoneCallData が設定されていません。");
                    continue;
                }

                // 着信を開始
                callManager.StartIncomingCall(entry.CallData);
                triggeredCallIds.Add(entry.CallId);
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

    /// <summary>
    /// 着信エントリ：着信データと発火条件をセットで管理
    /// </summary>
    [System.Serializable]
    public class PhoneCallEntry
    {
        [Tooltip("着信の一意なID（重複発火防止用）")]
        public string CallId;

        [Tooltip("着信データ")]
        public PhoneCallData CallData;

        [Tooltip("着信発火条件（FlagCondition）")]
        public FlagCondition Condition;
    }
}
