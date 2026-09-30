"""SQLite 数据访问层（标准库实现，无需 ORM）。

表结构覆盖：学生 / 实验 / 实验运行 / 操作记录 / 危险事件 /
问答记录 / 成绩 / 进度 / 视觉帧。
"""
import sqlite3
from contextlib import closing
from datetime import datetime
from pathlib import Path
from typing import Any, Dict, List, Optional

from . import config

_SCHEMA = """
CREATE TABLE IF NOT EXISTS students (
  student_id TEXT PRIMARY KEY,
  name TEXT, class_name TEXT,
  created_at TEXT
);
CREATE TABLE IF NOT EXISTS experiments (
  experiment_id TEXT PRIMARY KEY,
  name TEXT, created_at TEXT
);
CREATE TABLE IF NOT EXISTS experiment_runs (
  run_id TEXT PRIMARY KEY,
  student_id TEXT, experiment_id TEXT,
  started_at TEXT, ended_at TEXT,
  final_score REAL, status TEXT
);
CREATE TABLE IF NOT EXISTS operation_logs (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  run_id TEXT, student_id TEXT, experiment_id TEXT,
  operation TEXT, operation_type TEXT,
  liquid_a TEXT, liquid_b TEXT,
  temperature REAL, volume REAL,
  is_danger INTEGER DEFAULT 0, danger_level INTEGER DEFAULT 0, feedback TEXT,
  created_at TEXT
);
CREATE TABLE IF NOT EXISTS danger_events (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  run_id TEXT, student_id TEXT, experiment_id TEXT,
  danger_type TEXT, level INTEGER, message TEXT, choice TEXT,
  created_at TEXT
);
CREATE TABLE IF NOT EXISTS qa_records (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  run_id TEXT, student_id TEXT, experiment_id TEXT,
  question TEXT, answer TEXT, accurate INTEGER,
  related_topic TEXT, recommend_link TEXT,
  created_at TEXT
);
CREATE TABLE IF NOT EXISTS scores (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  run_id TEXT, student_id TEXT, experiment_id TEXT,
  score REAL, max_score REAL, created_at TEXT
);
CREATE TABLE IF NOT EXISTS progress_records (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  run_id TEXT, student_id TEXT, experiment_id TEXT,
  step_index INTEGER, step_title TEXT, progress REAL, created_at TEXT
);
CREATE TABLE IF NOT EXISTS vision_frames (
  id INTEGER PRIMARY KEY AUTOINCREMENT,
  run_id TEXT, student_id TEXT, experiment_id TEXT,
  filename TEXT, result TEXT, created_at TEXT
);
"""


def now_str() -> str:
    return datetime.now().strftime("%Y-%m-%d %H:%M:%S")


def init_db() -> None:
    Path(config.DB_PATH).parent.mkdir(parents=True, exist_ok=True)
    with closing(sqlite3.connect(config.DB_PATH, timeout=10)) as conn:
        conn.execute("PRAGMA journal_mode=WAL")
        conn.execute("PRAGMA busy_timeout=10000")
        conn.executescript(_SCHEMA)
        conn.commit()


def _connect() -> sqlite3.Connection:
    conn = sqlite3.connect(config.DB_PATH, timeout=10)
    conn.row_factory = sqlite3.Row
    conn.execute("PRAGMA busy_timeout=10000")  # 并发写等待 10s，避免 database is locked
    conn.execute("PRAGMA journal_mode=WAL")    # WAL：读写不互斥，多客户端可并发
    conn.execute("PRAGMA synchronous=NORMAL")  # WAL 下 NORMAL 足够安全且更快
    return conn


def insert(table: str, **fields: Any) -> int:
    with closing(_connect()) as conn:
        table_cols = {r[1] for r in conn.execute(f"PRAGMA table_info({table})")}
    if "created_at" in table_cols:
        fields.setdefault("created_at", now_str())
    # 只保留该表真实存在的列，避免向无此列的表插入
    fields = {k: v for k, v in fields.items() if k in table_cols}
    cols = ", ".join(fields.keys())
    placeholders = ", ".join(["?"] * len(fields))
    values = list(fields.values())
    with closing(_connect()) as conn:
        cur = conn.execute(
            f"INSERT INTO {table} ({cols}) VALUES ({placeholders})", values
        )
        conn.commit()
        return int(cur.lastrowid)


def fetchall(sql: str, params: Optional[tuple] = ()) -> List[Dict[str, Any]]:
    with closing(_connect()) as conn:
        rows = conn.execute(sql, params).fetchall()
        return [dict(r) for r in rows]


def fetchone(sql: str, params: Optional[tuple] = ()) -> Optional[Dict[str, Any]]:
    with closing(_connect()) as conn:
        row = conn.execute(sql, params).fetchone()
        return dict(row) if row else None


def execute(sql: str, params: tuple = ()) -> None:
    with closing(_connect()) as conn:
        conn.execute(sql, params)
        conn.commit()


# ---- 业务便捷方法 ----
def ensure_student(student_id: str) -> None:
    if not student_id:
        return
    existing = fetchone("SELECT student_id FROM students WHERE student_id=?", (student_id,))
    if not existing:
        insert("students", student_id=student_id, name="", class_name="",
               created_at=now_str())


def ensure_experiment(experiment_id: str) -> None:
    if not experiment_id:
        return
    existing = fetchone("SELECT experiment_id FROM experiments WHERE experiment_id=?",
                        (experiment_id,))
    if not existing:
        insert("experiments", experiment_id=experiment_id, name=experiment_id,
               created_at=now_str())


def ensure_run(run_id: str, student_id: str, experiment_id: str) -> None:
    if not run_id:
        return
    ensure_student(student_id)
    ensure_experiment(experiment_id)
    existing = fetchone("SELECT run_id FROM experiment_runs WHERE run_id=?", (run_id,))
    if not existing:
        insert("experiment_runs", run_id=run_id, student_id=student_id,
               experiment_id=experiment_id, started_at=now_str(),
               ended_at="", final_score=None, status="running")
