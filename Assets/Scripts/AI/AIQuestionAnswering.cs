using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using TMPro;
using ChemistryLab.Core;

namespace ChemistryLab.AI
{
    [Serializable]
    public class QARequest
    {
        public string studentId;
        public string experimentId;
        public string runId;
        public string question;
        public string context;
    }

    [Serializable]
    public class QAResponse
    {
        public string answer;
        public bool accurate;
        public string recommendLink;
        public string relatedTopic;
    }

    public class AIQuestionAnswering : MonoBehaviour
    {
        [Header("UI")]
        public TMP_InputField textInputField;
        public TMP_Text answerDisplay;
        public GameObject microphoneIcon;
        public GameObject loadingIndicator;
        public TMP_Text statusText;
        public TMP_Text voiceButtonLabel;
        public TMP_Text voicePanelStatus;

        [Header("API Config")]
        [SerializeField] private AppConfig config;
        public string qaEndpoint { get => _qaEp ?? config?.QaUrl ?? "http://localhost:8080/api/v1/vr/qa"; set => _qaEp = value; } private string _qaEp;
        public string studentId { get => _qasid ?? config?.studentId ?? "student_01"; set => _qasid = value; } private string _qasid;

        public event Action<string> OnAnswerReceived;
        private static readonly Dictionary<string, string> KnowledgeBase = new();

        static AIQuestionAnswering()
        {
            KnowledgeBase["浓硫酸"] = "浓硫酸（H2SO4）无色油状液体，密度1.84g/cm3。\n注意：稀释时须将酸缓慢倒入水中并不断搅拌！严禁水入酸！\n若不慎沾到皮肤，立即用大量水冲洗，再涂NaHCO3溶液。";
            KnowledgeBase["盐酸"] = "盐酸（HCl）是氯化氢的水溶液。强酸性，挥发性，与金属反应生成H2。\n- HCl + NaOH -> NaCl + H2O\n- 2HCl + Zn -> ZnCl2 + H2(g)";
            KnowledgeBase["氢氧化钠"] = "氢氧化钠（NaOH）俗称烧碱。强碱性，强腐蚀性，易潮解。\n注意：使用时戴护目镜和手套\n沾到皮肤用大量水冲洗，涂稀硼酸";
            KnowledgeBase["中和反应"] = "H+ + OH- -> H2O。酸和碱作用生成盐和水。\n- HCl + NaOH -> NaCl + H2O\n- H2SO4 + 2NaOH -> Na2SO4 + 2H2O";
            KnowledgeBase["酚酞"] = "酚酞：pH<8.2无色，pH 8.2-10红色，pH>10（浓碱）无色。滴加1-2滴即可。";
            KnowledgeBase["石蕊"] = "石蕊：pH<5红色（酸性），pH 5-8紫色（中性），pH>8蓝色（碱性）。";
            KnowledgeBase["过氧化氢"] = "过氧化氢（H2O2）俗称双氧水。在MnO2催化下分解：2H2O2 ->(MnO2) 2H2O + O2(g)。";
            KnowledgeBase["沉淀"] = "常见沉淀：白色BaSO4/AgCl（不溶稀硝酸），蓝色Cu(OH)2，红褐色Fe(OH)3。\nCuSO4+2NaOH->Cu(OH)2(s)+Na2SO4";
            KnowledgeBase["金属钠"] = "钠与水剧烈反应：2Na+2H2O->2NaOH+H2(g)。钠浮在水面，熔成银白色小球，四处游动。\n注意：取用钠用镊子，切绿豆大小，剩余放回煤油中。";
            KnowledgeBase["氯气"] = "氯气（Cl2）黄绿色有毒气体。\n注意：须在通风橱中操作！尾气用NaOH吸收。\nMnO2+4HCl(浓)->(加热)MnCl2+Cl2(g)+2H2O";
        }

        void Awake()
        {
            ServiceLocator.Register(this);
            if (config == null) config = AppConfig.Load();
        }
        void OnDestroy() => ServiceLocator.Unregister<AIQuestionAnswering>();

        public void OnTextSubmit()
        {
            if (textInputField == null || string.IsNullOrWhiteSpace(textInputField.text)) return;
            string question = textInputField.text.Trim();
            textInputField.text = "";
            AskQuestion(question);
        }

        public void AskQuestion(string question)
        {
            StartCoroutine(PostQuestion(question));
        }

        private IEnumerator PostQuestion(string question)
        {
            if (loadingIndicator) loadingIndicator.SetActive(true);
            if (statusText) statusText.text = "正在思考...";

            string localAnswer = SearchKnowledgeBase(question);
            string context = GetExperimentContext();

            var cfg = config ?? AppConfig.Load();
            var flow = ServiceLocator.Get<ExperimentFlowController>();
            var req = new QARequest
            {
                studentId = studentId,
                experimentId = flow?.CurrentExperiment?.id ?? cfg.experimentId,
                runId = flow?.CurrentTelemetryRunId ?? string.Empty,
                question = question,
                context = context
            };
            string json = JsonUtility.ToJson(req);

            using var www = new UnityWebRequest(qaEndpoint, "POST");
            byte[] body = System.Text.Encoding.UTF8.GetBytes(json);
            www.uploadHandler = new UploadHandlerRaw(body);
            www.downloadHandler = new DownloadHandlerBuffer();
            www.SetRequestHeader("Content-Type", "application/json");
            www.timeout = Mathf.RoundToInt(Mathf.Max(3f, cfg.webRequestTimeout));
            yield return www.SendWebRequest();

            if (loadingIndicator) loadingIndicator.SetActive(false);

            if (www.result == UnityWebRequest.Result.Success)
            {
                string backendAnswer = "";
                try { var parsed = JsonUtility.FromJson<QAResponse>(ChemistryLab.Core.ChemVRApi.Unwrap(www.downloadHandler.text)); backendAnswer = parsed != null ? parsed.answer : ""; } catch { backendAnswer = ""; }
                if (!string.IsNullOrWhiteSpace(backendAnswer)) Display(backendAnswer);
                else Display(!string.IsNullOrEmpty(localAnswer) ? localAnswer : GetFallbackAnswer(question));
            }
            else
            {
                Display(!string.IsNullOrEmpty(localAnswer) ? localAnswer : GetFallbackAnswer(question));
            }
            if (statusText) statusText.text = "";
        }

        private string SearchKnowledgeBase(string q)
        {
            foreach (var kv in KnowledgeBase)
                if (q.Contains(kv.Key)) return kv.Value;
            return "";
        }

        private string GetExperimentContext()
        {
            var fc = ServiceLocator.Get<ExperimentFlowController>();
            var step = fc?.GetCurrentStepData();
            return step != null ? $"当前实验步骤: {step.title} - {step.description}" : "实验已完成";
        }

        private string GetFallbackAnswer(string q)
        {
            string local = SearchKnowledgeBase(q);
            if (!string.IsNullOrEmpty(local)) return local;
            if (q.Contains("水") && q.Contains("硫酸")) return "浓硫酸稀释须将酸缓慢倒入水中并用玻璃棒搅拌。若水入酸，水密度小且反应放热会使水沸腾导致酸液飞溅。";
            if (q.Contains("中和")) return "中和反应是酸和碱生成盐和水，本质H++OH-->H2O。用酚酞或石蕊检验终点。";
            if (q.Contains("沉淀")) return "常见沉淀：白色BaSO4/AgCl（不溶稀硝酸），蓝色Cu(OH)2，红褐色Fe(OH)3。";
            return "抱歉，我暂不清楚这个问题。请尝试询问浓硫酸、盐酸、氢氧化钠、中和反应、酚酞、石蕊、过氧化氢、沉淀、金属钠、氯气等化学知识。";
        }
        public void StartVoiceInput()
        {
            var voice = ServiceLocator.Get<VoiceRecognitionManager>();
            if (voice == null) return;
            if (microphoneIcon) microphoneIcon.SetActive(true);
            if (statusText) statusText.text = voice.IsRecording() ? "正在录音..." : "正在启动麦克风...";
            voice.StartRecording();
        }

        public void ToggleVoiceInput()
        {
            var voice = ServiceLocator.Get<VoiceRecognitionManager>();
            if (voice == null) return;
            if (microphoneIcon) microphoneIcon.SetActive(true);
            if (statusText) statusText.text = voice.IsRecording() ? "正在停止并识别..." : "正在聆听...";
            voice.ToggleRecording();
        }

        public void SetVoiceRecordingState(bool recording, string status)
        {
            if (voiceButtonLabel != null) voiceButtonLabel.text = recording ? "停止语音" : "开始语音";
            if (voicePanelStatus != null) voicePanelStatus.text = status ?? "";
            if (microphoneIcon != null) microphoneIcon.SetActive(recording);
        }

        public void StopVoiceInput()
        {
            if (microphoneIcon) microphoneIcon.SetActive(false);
            if (statusText) statusText.text = "正在识别...";
            ServiceLocator.Get<VoiceRecognitionManager>()?.StopRecording();
        }

        /// <summary>
        /// 展示并播报已经由语音后端回答的问题。
        /// 该入口不会再次调用 /api/vr/qa，避免同一条语音问题重复记录。
        /// </summary>
        public void DisplayExternalAnswer(string answer)
        {
            if (string.IsNullOrWhiteSpace(answer)) return;
            if (loadingIndicator) loadingIndicator.SetActive(false);
            if (statusText) statusText.text = "";
            Display(answer);
        }

        /// <summary>
        /// 显示语音后端已处理但暂时没有答案的可重试提示。
        /// 不提交新的 QA 请求，避免同一条语音问题重复写入日志。
        /// </summary>
        public void DisplayVoiceRetryPrompt(string message = "暂时没有得到有效答案，请再试一次。")
        {
            if (loadingIndicator) loadingIndicator.SetActive(false);
            if (answerDisplay) answerDisplay.text = message;
            if (statusText) statusText.text = message;
            ServiceLocator.Get<VoiceFeedbackTTS>()?.Speak(message);
        }

        private void Display(string answer)
        {
            if (answerDisplay) answerDisplay.text = answer;
            OnAnswerReceived?.Invoke(answer);
            // 语音反馈闭环：朗读 AI 回答（长答案自动截断）
            var tts = ServiceLocator.Get<VoiceFeedbackTTS>();
            if (tts != null && !string.IsNullOrEmpty(answer))
            {
                tts.Speak(answer);
            }
        }
    }
}
