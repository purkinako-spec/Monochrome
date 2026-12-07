using System;
using System.Collections.Generic;
using UnityEngine;
using Runtime.Dialogue.Core;
using Runtime.Dialogue.Logic;

namespace Monochrome.Core.Dialogue
{
    /// <summary>
    /// 電話着信データを定義する ScriptableObject
    /// </summary>
    [CreateAssetMenu(fileName = "PhoneCallData", menuName = "Monochrome/Dialogue/Phone Call Data")]
    public class PhoneCallData : ScriptableObject
    {
        [Header("識別子")]
        [SerializeField] private string callId;
        /// <summary>着信の一意なID</summary>
        public string CallId => callId;

        [Header("発生条件")]
        [SerializeField] private List<FlagCondition> conditions = new List<FlagCondition>();
        /// <summary>発生条件（フラグ条件のリスト）</summary>
        public IReadOnlyList<FlagCondition> Conditions => conditions;

        [Header("発生確率")]
        [SerializeField] [Range(0f, 1f)] private float probability = 1f;
        /// <summary>発生確率（0.0〜1.0）</summary>
        public float Probability => probability;

        [Header("着信設定")]
        [SerializeField] private bool pauseOnRing = true;
        /// <summary>着信時にゲームを一時停止するか</summary>
        public bool PauseOnRing => pauseOnRing;

        [Header("会話データ（アドレス指定）")]
        [SerializeField] private string dialogueContainerAddress;
        /// <summary>DialogueContainer のアドレス（Addressable 等で使用）</summary>
        public string DialogueContainerAddress => dialogueContainerAddress;

        [Header("会話データ（直接指定）")]
        [SerializeField] private DialogueContainer directContainer;
        /// <summary>直接指定する DialogueContainer</summary>
        public DialogueContainer DirectContainer => directContainer;

        [Header("開始ノード")]
        [SerializeField] private string startNodeId;
        /// <summary>会話開始ノードID</summary>
        public string StartNodeId => startNodeId;

        [Header("スタイル")]
        [SerializeField] private bool usePhoneDialogueStyle = true;
        /// <summary>電話専用の会話スタイルを使用するか</summary>
        public bool UsePhoneDialogueStyle => usePhoneDialogueStyle;
    }
}
