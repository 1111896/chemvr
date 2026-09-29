const $ = (id) => document.getElementById(id);
const api = async (path) => {
  const r = await fetch(path);
  return r.ok ? r.json() : [];
};
const esc = (s) => String(s ?? "").replace(/[&<>]/g, (c) =>
  ({ "&": "&amp;", "<": "&lt;", ">": "&gt;" }[c]));
const levelName = ["", "提示", "警告", "严重", "极度危险"];
const choiceName = { proceed: "继续(体验后果)", cancel: "取消", "": "未选择" };

let currentStudent = "";
let currentRun = "";

async function loadHealth() {
  try {
    const h = await api("/health");
    const badge = $("asrBadge");
    if (h.asr_ready) {
      badge.textContent = "语音引擎：在线(Vosk)";
      badge.className = "badge badge-ok";
    } else {
      badge.textContent = "语音引擎：" + (h.asr || "未就绪");
      badge.className = "badge badge-warn";
    }
  } catch { /* ignore */ }
}

async function loadStudents() {
  const students = await api("/api/vr/students");
  const sel = $("studentSel");
  sel.innerHTML = '<option value="">全部学生</option>' +
    students.map((s) => `<option value="${esc(s.student_id)}">${esc(s.student_id)}</option>`).join("");
}

async function loadRuns() {
  const q = currentStudent ? "?studentId=" + encodeURIComponent(currentStudent) : "";
  const runs = await api("/api/vr/runs" + q);
  const sel = $("runSel");
  sel.innerHTML = '<option value="">全部运行</option>' +
    runs.map((r) => `<option value="${esc(r.run_id)}">${esc(r.run_id)} · ${esc(r.experiment_id)} · ${esc(r.started_at)}</option>`).join("");
  $("runMeta").textContent = runs.length ? `共 ${runs.length} 次运行` : "";
}

function queryFor(base) {
  if (currentRun) return `${base}?runId=${encodeURIComponent(currentRun)}`;
  if (currentStudent) return `${base}?studentId=${encodeURIComponent(currentStudent)}`;
  return base;
}

async function refresh() {
  const ops = await api(queryFor("/api/vr/operations"));
  const dangers = await api(queryFor("/api/vr/danger/list"));
  const qas = await api(queryFor("/api/vr/qa"));
  const scores = await api(queryFor("/api/vr/scores"));
  const progress = currentRun
    ? await api(`/api/vr/progress?runId=${encodeURIComponent(currentRun)}`) : [];

  $("statOps").textContent = ops.length;
  $("statDanger").textContent = dangers.length;
  $("statQa").textContent = qas.length;
  const finished = scores.filter((s) => s.score != null);
  $("statScore").textContent = finished.length ? finished[finished.length - 1].score : "—";

  $("opsBody").innerHTML = ops.length ? ops.map((o) => `
    <tr>
      <td>${o.id}</td><td>${esc(o.created_at)}</td>
      <td>${esc(o.operation || o.operation_type)}</td>
      <td>${esc(o.liquid_a)} → ${esc(o.liquid_b)}</td>
      <td>${o.temperature ?? ""}</td><td>${o.volume ?? ""}</td>
      <td>${o.is_danger ? `<span class="tag-danger">危险 L${o.danger_level}</span>` : '<span class="tag-ok">正常</span>'}</td>
    </tr>`).join("") : '<tr><td colspan="7" class="empty">暂无数据</td></tr>';

  $("dangerBody").innerHTML = dangers.length ? dangers.map((d) => `
    <tr>
      <td>${d.id}</td><td>${esc(d.created_at)}</td>
      <td><span class="level lv${d.level}">${levelName[d.level] || d.level}</span></td>
      <td>${esc(d.danger_type)}</td><td>${esc(d.message)}</td>
      <td>${choiceName[d.choice] || esc(d.choice)}</td>
    </tr>`).join("") : '<tr><td colspan="6" class="empty">暂无安全事件</td></tr>';

  $("qaBody").innerHTML = qas.length ? qas.map((q) => `
    <tr>
      <td>${q.id}</td><td>${esc(q.created_at)}</td>
      <td>${esc(q.question)}</td><td>${esc(q.answer)}</td>
      <td>${q.accurate ? '<span class="tag-ok">可靠</span>' : "—"}</td>
    </tr>`).join("") : '<tr><td colspan="5" class="empty">暂无问答</td></tr>';

  $("scoreBody").innerHTML = scores.length ? scores.map((s) => `
    <tr><td>${esc(s.created_at)}</td><td>${s.score}</td><td>${s.max_score ?? 100}</td></tr>`).join("")
    : '<tr><td colspan="3" class="empty">暂无成绩</td></tr>';

  $("progressBody").innerHTML = progress.length ? progress.map((p) => `
    <tr><td>${esc(p.created_at)}</td><td>${p.step_index}</td><td>${esc(p.step_title)}</td>
    <td>${Math.round((p.progress || 0) * 100)}%</td></tr>`).join("")
    : '<tr><td colspan="4" class="empty">选择具体运行可查看进度</td></tr>';
}

document.querySelectorAll(".tab").forEach((t) =>
  t.addEventListener("click", () => {
    document.querySelectorAll(".tab").forEach((x) => x.classList.remove("active"));
    document.querySelectorAll(".panel").forEach((x) => x.classList.remove("active"));
    t.classList.add("active");
    $("tab-" + t.dataset.tab).classList.add("active");
  }));

$("studentSel").addEventListener("change", async (e) => {
  currentStudent = e.target.value;
  currentRun = "";
  await loadRuns();
  await refresh();
});
$("runSel").addEventListener("change", async (e) => {
  currentRun = e.target.value;
  await refresh();
});
$("refreshBtn").addEventListener("click", async () => {
  await loadStudents(); await loadRuns(); await refresh(); await loadHealth();
});

(async function init() {
  await loadHealth();
  await loadStudents();
  await loadRuns();
  await refresh();
})();
