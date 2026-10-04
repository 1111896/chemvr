using System;

namespace ChemistryLab.Core
{
    /// <summary>
    /// ChemVR API 统一响应体解包工具。
    /// 后端返回 {code, message, data} 结构，本工具提取 data 字段的原始 JSON，
    /// 使现有 JsonUtility.FromJson<T>() 调用无需改动数据类定义。
    /// 非统一格式（如 actuator、Python 端直接返回）原样透传。
    /// </summary>
    public static class ChemVRApi
    {
        /// <summary>
        /// 解包统一响应体，返回 data 字段的 JSON 字符串。
        /// 若输入不是统一响应体格式，原样返回。
        /// </summary>
        public static string Unwrap(string json)
        {
            if (string.IsNullOrEmpty(json)) return json;
            json = json.Trim();
            if (json[0] != '{') return json;

            int codeIdx = IndexOfField(json, "\"code\"");
            int dataIdx = IndexOfField(json, "\"data\"");
            if (codeIdx < 0 || dataIdx < 0) return json;

            // 找到 data 字段值的起始位置
            int colonIdx = json.IndexOf(':', dataIdx);
            if (colonIdx < 0) return json;
            int start = colonIdx + 1;
            while (start < json.Length && char.IsWhiteSpace(json[start])) start++;
            if (start >= json.Length) return json;

            int end = FindValueEnd(json, start);
            if (end <= start) return json;
            return json.Substring(start, end - start);
        }

        private static int IndexOfField(string json, string field)
        {
            int idx = json.IndexOf(field, StringComparison.Ordinal);
            return idx;
        }

        private static int FindValueEnd(string json, int start)
        {
            char c = json[start];
            if (c == '{') return FindMatching(json, start, '{', '}');
            if (c == '[') return FindMatching(json, start, '[', ']');
            if (c == '"') return FindStringEnd(json, start);
            // 数字、布尔、null：读到逗号或闭合括号
            int i = start;
            while (i < json.Length && json[i] != ',' && json[i] != '}' && json[i] != ']') i++;
            return i;
        }

        private static int FindMatching(string json, int start, char open, char close)
        {
            int depth = 0;
            bool inString = false;
            for (int i = start; i < json.Length; i++)
            {
                char ch = json[i];
                if (ch == '"' && (i == 0 || json[i - 1] != '\\')) inString = !inString;
                if (inString) continue;
                if (ch == open) depth++;
                else if (ch == close) { depth--; if (depth == 0) return i + 1; }
            }
            return -1;
        }

        private static int FindStringEnd(string json, int start)
        {
            for (int i = start + 1; i < json.Length; i++)
            {
                if (json[i] == '"' && json[i - 1] != '\\') return i + 1;
            }
            return -1;
        }
    }
}
