"""
ChemVR 性能数据采集脚本
采集后端 API 响应时间、Python AI 服务延迟、系统资源等指标，生成量化报告。
用法：python perf_collect.py [--duration 60] [--output perf_report.json]
"""
import argparse
import json
import time
import urllib.request
import urllib.error
from datetime import datetime
from statistics import mean, median


def http_get(url, timeout=5):
    try:
        req = urllib.request.Request(url)
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            return resp.status, json.loads(resp.read().decode())
    except Exception as e:
        return None, {"error": str(e)}


def http_post(url, payload, timeout=10):
    try:
        data = json.dumps(payload).encode()
        req = urllib.request.Request(url, data=data, headers={"Content-Type": "application/json"})
        start = time.time()
        with urllib.request.urlopen(req, timeout=timeout) as resp:
            elapsed = (time.time() - start) * 1000
            return resp.status, json.loads(resp.read().decode()), elapsed
    except Exception as e:
        return None, {"error": str(e)}, 0


def collect_java_metrics(base="http://localhost:8080"):
    """采集 Java 后端 Actuator 指标"""
    result = {}

    # 健康状态
    status, health = http_get(f"{base}/actuator/health")
    result["health"] = health.get("status") if status == 200 else "DOWN"

    # HTTP 请求指标
    status, req_metrics = http_get(f"{base}/actuator/metrics/http.server.requests")
    if status == 200 and "measurements" in req_metrics:
        for m in req_metrics["measurements"]:
            if m["statistic"] == "COUNT":
                result["http_request_count"] = m["value"]
            elif m["statistic"] == "TOTAL_TIME":
                result["http_total_time_s"] = round(m["value"], 3)
            elif m["statistic"] == "MAX":
                result["http_max_time_s"] = round(m["value"], 3)

    # JVM 内存
    status, mem = http_get(f"{base}/actuator/metrics/jvm.memory.used")
    if status == 200 and "measurements" in mem:
        for m in mem["measurements"]:
            if m["statistic"] == "VALUE":
                result["jvm_memory_used_mb"] = round(m["value"] / 1024 / 1024, 1)

    # JVM GC
    status, gc = http_get(f"{base}/actuator/metrics/jvm.gc.pause")
    if status == 200 and "measurements" in gc:
        for m in gc["measurements"]:
            if m["statistic"] == "COUNT":
                result["gc_count"] = m["value"]
            elif m["statistic"] == "TOTAL_TIME":
                result["gc_total_time_s"] = round(m["value"], 3)

    # CPU
    status, cpu = http_get(f"{base}/actuator/metrics/system.cpu.usage")
    if status == 200 and "measurements" in cpu:
        for m in cpu["measurements"]:
            if m["statistic"] == "VALUE":
                result["system_cpu_usage"] = round(m["value"] * 100, 1)

    return result


def collect_python_metrics(base="http://localhost:8090"):
    """采集 Python AI 服务指标"""
    result = {}
    status, health = http_get(f"{base}/health")
    result["health"] = health.get("status") if status == 200 else "DOWN"
    if status == 200:
        result["details"] = health
    return result


def benchmark_qa(base="http://localhost:8080", questions=None, runs=3):
    """压测 QA 接口响应时间"""
    if questions is None:
        questions = [
            "浓硫酸稀释时应该注意什么",
            "为什么要把浓硫酸倒入水中",
            "钠与水反应有什么现象",
            "氯气制备的尾气怎么处理",
        ]
    latencies = []
    results = []
    for q in questions:
        for _ in range(runs):
            payload = {"question": q, "studentId": "perf_test", "experimentId": "exp_acid_dilution", "runId": "perf"}
            status, resp, elapsed = http_post(f"{base}/api/v1/vr/qa", payload)
            latencies.append(elapsed)
            results.append({"question": q, "status": status, "latency_ms": round(elapsed, 1),
                            "answer_len": len(resp.get("answer", "")) if isinstance(resp, dict) else 0})
    return {
        "avg_latency_ms": round(mean(latencies), 1) if latencies else 0,
        "median_latency_ms": round(median(latencies), 1) if latencies else 0,
        "max_latency_ms": round(max(latencies), 1) if latencies else 0,
        "min_latency_ms": round(min(latencies), 1) if latencies else 0,
        "total_requests": len(latencies),
        "details": results,
    }


def main():
    parser = argparse.ArgumentParser(description="ChemVR 性能数据采集")
    parser.add_argument("--java-url", default="http://localhost:8080")
    parser.add_argument("--python-url", default="http://localhost:8090")
    parser.add_argument("--output", default="perf_report.json")
    args = parser.parse_args()

    print("=" * 60)
    print("ChemVR 性能数据采集")
    print(f"时间: {datetime.now().strftime('%Y-%m-%d %H:%M:%S')}")
    print("=" * 60)

    report = {
        "timestamp": datetime.now().isoformat(),
        "java_backend": collect_java_metrics(args.java_url),
        "python_ai": collect_python_metrics(args.python_url),
    }

    print("\n[1/3] Java 后端指标:")
    for k, v in report["java_backend"].items():
        print(f"  {k}: {v}")

    print("\n[2/3] Python AI 服务:")
    for k, v in report["python_ai"].items():
        print(f"  {k}: {v}")

    print("\n[3/3] QA 接口压测 (4题 x 3次)...")
    report["qa_benchmark"] = benchmark_qa(args.java_url)
    bm = report["qa_benchmark"]
    print(f"  平均延迟: {bm['avg_latency_ms']}ms")
    print(f"  中位延迟: {bm['median_latency_ms']}ms")
    print(f"  最大延迟: {bm['max_latency_ms']}ms")
    print(f"  总请求数: {bm['total_requests']}")

    with open(args.output, "w", encoding="utf-8") as f:
        json.dump(report, f, ensure_ascii=False, indent=2)

    print(f"\n报告已保存: {args.output}")
    print("\n答辩口径建议:")
    print(f"  - 后端 API 平均响应: {bm['avg_latency_ms']}ms")
    print(f"  - 系统健康: {report['java_backend'].get('health', 'N/A')}")
    print(f"  - JVM 内存: {report['java_backend'].get('jvm_memory_used_mb', 'N/A')}MB")


if __name__ == "__main__":
    main()
