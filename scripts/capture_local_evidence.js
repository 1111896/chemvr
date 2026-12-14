const fs = require("fs");
const path = require("path");
const { chromium } = require("C:/Users/臣臣/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/node_modules/playwright");

const root = "C:/Users/臣臣/Desktop/My project (1)";
const outDir = path.join(root, "outputs", "quarterly_report_2026_q3");
fs.mkdirSync(outDir, { recursive: true });

async function main() {
  const edgePath = "C:/Program Files (x86)/Microsoft/Edge/Application/msedge.exe";
  const browser = await chromium.launch({
    headless: true,
    executablePath: fs.existsSync(edgePath) ? edgePath : chromium.executablePath(),
  });
  const context = await browser.newContext({
    viewport: { width: 1920, height: 1080 },
    deviceScaleFactor: 1,
  });
  const page = await context.newPage();
  page.on("dialog", async (dialog) => {
    try {
      await dialog.accept();
    } catch (_) {
      // Ignore dialogs that already closed during a page refresh.
    }
  });

  await page.goto("http://localhost:8080/", { waitUntil: "networkidle", timeout: 30000 });
  await page.waitForTimeout(900);

  const seed = page.getByRole("button", { name: /演示数据/ });
  if (await seed.count()) {
    await seed.click();
    await page.waitForTimeout(1800);
  }

  const shots = [
    ["本机运行-教师端数据总览-实时.png", "dashboard"],
    ["本机运行-教师端实验管理-实时.png", "experiments"],
    ["本机运行-教师端风险监控-实时.png", "danger"],
    ["本机运行-教师端AI知识库-实时.png", "qa"],
    ["本机运行-教师端AI分析-实时.png", "analysis"],
    ["本机运行-教师端操作日志-实时.png", "logs"],
    ["本机运行-教师端学生管理-实时.png", "students"],
    ["本机运行-教师端成绩查询-实时.png", "scores"],
  ];

  for (const [fileName, tabId] of shots) {
    await page.evaluate((id) => window.showTab(id), tabId);
    await page.waitForTimeout(650);
    await page.screenshot({ path: path.join(outDir, fileName), fullPage: true });
  }

  const bigscreen = await context.newPage();
  await bigscreen.goto("http://localhost:8080/bigscreen.html?demo=1", { waitUntil: "networkidle", timeout: 30000 });
  await bigscreen.waitForTimeout(1600);
  await bigscreen.screenshot({
    path: path.join(outDir, "本机运行-数字大屏-实时.png"),
    fullPage: false,
  });

  const monitor = await context.newPage();
  await monitor.goto("http://localhost:8080/monitor.html", { waitUntil: "networkidle", timeout: 30000 });
  await monitor.waitForTimeout(1200);
  await monitor.screenshot({
    path: path.join(outDir, "本机运行-系统监控-实时.png"),
    fullPage: true,
  });

  await browser.close();
  console.log(JSON.stringify({ output: outDir, count: shots.length + 2 }));
}

main().catch((error) => {
  console.error(error.stack || error);
  process.exit(1);
});
