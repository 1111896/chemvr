"""LLM 通道自检：配置好 backend/.env 后运行，验证大模型真实可用。

用法：
    .venv\\Scripts\\python.exe tests\\llm_check.py

验证内容：
    1) AI 问答（llm.answer）：对「浓硫酸怎么稀释」返回可读中文回答
    2) 危险判定（llm.judge_danger）：对「把水倒入浓硫酸」判定 danger=true
未配置 LLM_API_KEY 时跳过真实调用并给出配置指引。
"""
import asyncio
import sys
from pathlib import Path

sys.path.insert(0, str(Path(__file__).resolve().parent.parent))

from app import config  # noqa: E402
from app.services import llm  # noqa: E402


async def main() -> int:
    print(f"LLM 配置: base={config.LLM_BASE_URL} model={config.LLM_MODEL} enabled={llm.enabled()}")
    if not llm.enabled():
        print("未配置 LLM_API_KEY，跳过真实调用（当前走本地知识库/规则兜底）。")
        print("配置方法：复制 backend/.env.example 为 backend/.env 并填入 LLM_API_KEY 等，重启服务。")
        return 0

    answer = await llm.answer("浓硫酸怎么稀释？", "浓硫酸稀释实验")
    print("[1/2] 问答:", (answer or "")[:100].replace("\n", " "))
    if not answer:
        print("      FAIL: 大模型未返回回答")
        return 1

    verdict = await llm.judge_danger("把水倒入浓硫酸", "水 (H2O)", "浓硫酸 (H2SO4)", 25, 50)
    print("[2/2] 危险判定:", verdict)
    if not (verdict and verdict.get("danger")):
        print("      FAIL: 大模型未识别出高危操作")
        return 1

    print("结果: PASS（LLM 问答 + 危险判定链路均可用）")
    return 0


if __name__ == "__main__":
    sys.exit(asyncio.run(main()))
