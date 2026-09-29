"""接口冒烟测试：服务启动后运行  .venv\\Scripts\\python.exe tests\\smoke_test.py"""
import json

import httpx

BASE = "http://localhost:8080"
c = httpx.Client(base_url=BASE, timeout=10)
passed = 0
failed = 0


def check(name, cond, extra=""):
    global passed, failed
    if cond:
        passed += 1
        print(f"  [PASS] {name}")
    else:
        failed += 1
        print(f"  [FAIL] {name}  {extra}")


# 1. 健康检查
r = c.get("/health")
check("GET /health 200", r.status_code == 200, r.text)
print("       asr =", r.json().get("asr"))

# 2. AI 问答（无 key 时走本地知识库）
r = c.post("/api/vr/qa", json={
    "studentId": "2024001", "experimentId": "exp_acid_dilution",
    "runId": "run_test_001", "question": "浓硫酸怎么稀释？", "context": ""})
data = r.json()
check("POST /qa 返回 answer", r.status_code == 200 and bool(data.get("answer")), r.text)

# 3. 极度危险：水 -> 浓硫酸
r = c.post("/api/vr/uploadOperation", json={
    "studentId": "2024001", "experimentId": "exp_acid_dilution", "runId": "run_test_001",
    "operation": "Pour 水 into 浓硫酸", "operationType": "pour",
    "liquidA": "水 (H2O)", "liquidB": "浓硫酸 (H2SO4)", "temperature": 25, "volume": 50})
data = r.json()
check("水入浓硫酸 -> DANGER L4",
      data.get("status") == "DANGER" and data.get("dangerLevel") == 4, json.dumps(data, ensure_ascii=False))

# 4. 正确：浓硫酸 -> 水
r = c.post("/api/vr/uploadOperation", json={
    "studentId": "2024001", "experimentId": "exp_acid_dilution", "runId": "run_test_001",
    "operation": "Pour 浓硫酸 into 水", "operationType": "pour",
    "liquidA": "浓硫酸 (H2SO4)", "liquidB": "水 (H2O)", "temperature": 30, "volume": 60})
data = r.json()
check("酸入水 -> OK", data.get("status") == "OK", json.dumps(data, ensure_ascii=False))

# 5. 氯气无通风橱
r = c.post("/api/vr/uploadOperation", json={
    "studentId": "2024001", "experimentId": "exp_chlorine", "runId": "run_test_002",
    "operation": "制取氯气", "operationType": "pour",
    "liquidA": "盐酸 (HCl)", "liquidB": "二氧化锰 (MnO2)"})
data = r.json()
check("氯气无通风橱 -> DANGER L3",
      data.get("status") == "DANGER" and data.get("dangerLevel") == 3, json.dumps(data, ensure_ascii=False))

# 6. 危险拦截 / 上报
r = c.post("/api/vr/danger/intercept", json={
    "studentId": "2024001", "experimentId": "exp_acid_dilution", "runId": "run_test_001",
    "dangerLevel": 4, "dangerType": "chemical_reaction", "message": "水入酸", "studentProceeded": False})
check("POST /danger/intercept", r.json().get("status") == "INTERCEPTED", r.text)
r = c.post("/api/vr/danger/report", json={
    "studentId": "2024001", "experimentId": "exp_acid_dilution", "runId": "run_test_001",
    "dangerLevel": 4, "dangerType": "chemical_reaction", "message": "水入酸", "studentProceeded": True})
check("POST /danger/report", r.json().get("status") == "OK", r.text)

# 7. 进度 / 成绩
r = c.post("/api/vr/progress", json={
    "studentId": "2024001", "experimentId": "exp_acid_dilution", "runId": "run_test_001",
    "stepIndex": 2, "stepTitle": "稀释浓硫酸", "progress": 0.4})
check("POST /progress", r.json().get("status") == "OK", r.text)
r = c.post("/api/vr/submitScore", json={
    "studentId": "2024001", "experimentId": "exp_acid_dilution", "runId": "run_test_001",
    "score": 85, "maxScore": 100})
check("POST /submitScore", r.json().get("status") == "OK", r.text)

# 8. 看板查询
for path in ["/api/vr/students", "/api/vr/runs", "/api/vr/operations?runId=run_test_001",
             "/api/vr/danger/list?runId=run_test_001", "/api/vr/qa?runId=run_test_001",
             "/api/vr/scores?runId=run_test_001", "/api/vr/progress?runId=run_test_001"]:
    r = c.get(path)
    check(f"GET {path}", r.status_code == 200, r.text)

# 9. 看板静态页
r = c.get("/web/index.html")
check("GET /web/index.html", r.status_code == 200 and "ChemVR" in r.text, r.text)

# 10. 语音流式 start（模型未就绪时应返回 UNAVAILABLE 而非 500）
r = c.post("/api/vr/speech/stream/start", json={
    "sessionId": "sess_1", "sampleRate": 16000, "studentId": "2024001",
    "experimentId": "exp_acid_dilution", "runId": "run_test_001"})
check("POST /speech/stream/start 不报错", r.status_code == 200, r.text)
print("       stream start ->", r.json())

print(f"\n结果：{passed} 通过, {failed} 失败")
raise SystemExit(1 if failed else 0)
