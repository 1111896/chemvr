"""业务事件回写 Java 主服务（统一落库）。

Python AI 服务处理完操作/危险/问答/成绩等业务事件后，异步把同一份数据
转发给 Java（默认 http://localhost:8080），教师看板只从 Java 读，保证
无论客户端走 8080 还是 8090，数据最终都进同一个主库。

特性：fire-and-forget（不阻塞、不影响返回给客户端的结果），
Java 不可达时静默降级（Python 侧 SQLite 仍有留痕）。
"""
import asyncio
from typing import Any, Dict, Optional

import httpx

from .. import config

_client: Optional[httpx.AsyncClient] = None


def _get_client() -> Optional[httpx.AsyncClient]:
    global _client
    if not config.JAVA_FORWARD_URL:
        return None
    if _client is None:
        _client = httpx.AsyncClient(
            base_url=config.JAVA_FORWARD_URL,
            timeout=httpx.Timeout(4.0, connect=2.0),
        )
    return _client


async def _send(endpoint: str, payload: Dict[str, Any]) -> None:
    client = _get_client()
    if client is None:
        return
    try:
        resp = await client.post(endpoint, json=payload)
        if resp.status_code >= 400:
            print(f"[Forward] {endpoint} -> HTTP {resp.status_code}")
    except Exception as exc:  # noqa: BLE001
        # Java 未启动/网络问题：静默降级，不影响主流程
        print(f"[Forward] {endpoint} 跳过：{type(exc).__name__}")


def forward(endpoint: str, payload: Dict[str, Any]) -> None:
    """在路由中调用：把转发任务丢到事件循环后台执行（立即返回，不阻塞）。"""
    if not config.JAVA_FORWARD_URL:
        return
    try:
        asyncio.create_task(_send(endpoint, payload))
    except RuntimeError:
        # 无运行中的事件循环（极端情况）：忽略
        pass
