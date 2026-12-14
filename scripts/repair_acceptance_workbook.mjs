import fs from "node:fs/promises";
import { FileBlob, SpreadsheetFile } from "@oai/artifact-tool";

const root = process.cwd();
const workbookPath =
  process.argv[2] ??
  `${root}/outputs/019ffa30-1095-7a50-83ee-eebc90a05084/ChemVR真机验收表.xlsx`;
const outputDir =
  process.argv[3] ??
  `${root}/outputs/019ffa30-1095-7a50-83ee-eebc90a05084`;
const outputPath = `${outputDir}/ChemVR真机验收表.xlsx`;

await fs.mkdir(outputDir, { recursive: true });

const input = await FileBlob.load(workbookPath);
const workbook = await SpreadsheetFile.importXlsx(input);
const acceptance = workbook.worksheets.getItem("真机验收表");
const summary = workbook.worksheets.getItem("统计与说明");

const before = await workbook.inspect({
  kind: "table",
  sheetId: "真机验收表",
  range: "A1:F25",
  include: "values,formulas",
  tableMaxRows: 25,
  tableMaxCols: 6,
  maxChars: 12000,
});
console.log("BEFORE");
console.log(before.ndjson);

for (const [sheetName, fileName] of [
  ["真机验收表", "preview_acceptance_before.png"],
  ["统计与说明", "preview_summary_before.png"],
]) {
  const preview = await workbook.render({
    sheetName,
    autoCrop: "all",
    scale: 1,
    format: "png",
  });
  await fs.writeFile(`${outputDir}/${fileName}`, new Uint8Array(await preview.arrayBuffer()));
}

acceptance.getRange("E5:E7").values = [
  ["mvn test/package、smoke.ps1 已通过；后端服务可启动并响应教师端接口"],
  ["smoke.ps1：SYSTEM_STATUS、QA_ACCURATE、VISION_FRAME_STATUS 均通过"],
  ["verify.ps1、dotnet 双程序集编译、Unity 8 组批处理自检均通过"],
];
acceptance.getRange("F5:F7").values = [
  ["机器已验证"],
  ["机器已验证"],
  ["机器已验证"],
];
acceptance.getRange("F8:F25").values = Array.from({ length: 18 }, () => ["待真机验收"]);

summary.getRange("A1").clear({ applyTo: "contents" });
summary.getRange("A4:A10").values = [
  ["待真机验收"],
  ["机器已验证"],
  ["通过"],
  ["部分通过"],
  ["未通过"],
  ["总条目"],
  ["真机通过率"],
];
summary.getRange("B4:B10").formulas = [
  ['=COUNTIF(\'真机验收表\'!$F$5:$F$25,"待真机验收")'],
  ['=COUNTIF(\'真机验收表\'!$F$5:$F$25,"机器已验证")'],
  ['=COUNTIF(\'真机验收表\'!$F$5:$F$25,"通过")'],
  ['=COUNTIF(\'真机验收表\'!$F$5:$F$25,"部分通过")'],
  ['=COUNTIF(\'真机验收表\'!$F$5:$F$25,"未通过")'],
  ['=COUNTA(\'真机验收表\'!$A$5:$A$25)'],
  ['=IF(COUNTA(\'真机验收表\'!$A$5:$A$25)=0,0,COUNTIF(\'真机验收表\'!$F$5:$F$25,"通过")/COUNTA(\'真机验收表\'!$A$5:$A$25))'],
];
summary.getRange("C4:C10").values = [
  ["尚未连接 Quest/PICO 或完成录屏的条目"],
  ["已有本机/工程自动化证据，不代表头显真机通过"],
  ["已完成并留存真机证据的条目"],
  ["可演示但仍有细节未达标的条目"],
  ["需要继续修复的条目"],
  ["验收清单总条目数"],
  ["仅按“通过”统计，不把机器已验证计入真机通过"],
];
summary.getRange("A:A").format.columnWidth = 18;
summary.getRange("B:B").format.columnWidth = 12;
summary.getRange("C:C").format.columnWidth = 52;
summary.getRange("A4:C10").format.wrapText = true;
summary.getRange("A4:C10").format.verticalAlignment = "center";
summary.getRange("A4:C10").format.rowHeight = 30;
summary.getRange("A3:C3").format = {
  fill: "#1F4E78",
  font: { name: "Microsoft YaHei", bold: true, color: "#FFFFFF" },
  horizontalAlignment: "center",
  verticalAlignment: "center",
};
summary.getRange("A3:C3").format.rowHeight = 24;
summary.getRange("B4:B9").format.numberFormat = "0";
summary.getRange("B10").format.numberFormat = "0%";

acceptance.getRange("A:A").format.columnWidth = 8;
acceptance.getRange("B:B").format.columnWidth = 16;
acceptance.getRange("C:C").format.columnWidth = 20;
acceptance.getRange("D:D").format.columnWidth = 38;
acceptance.getRange("E:E").format.columnWidth = 34;
acceptance.getRange("F:F").format.columnWidth = 14;
acceptance.getRange("A4:F25").format.wrapText = true;
acceptance.getRange("A4:F25").format.verticalAlignment = "center";
acceptance.getRange("A5:F25").format.rowHeight = 34;
acceptance.getRange("A4:F4").format.rowHeight = 28;

workbook.recalculate();

const after = await workbook.inspect({
  kind: "table",
  sheetId: "统计与说明",
  range: "A1:C10",
  include: "values,formulas",
  tableMaxRows: 10,
  tableMaxCols: 3,
  maxChars: 8000,
});
console.log("AFTER");
console.log(after.ndjson);

const errors = await workbook.inspect({
  kind: "match",
  searchTerm: "#REF!|#DIV/0!|#VALUE!|#NAME\\?|#N/A|#NUM!|#NULL!|#SPILL!|#CALC!",
  options: { useRegex: true, maxResults: 100 },
  summary: "acceptance workbook formula error scan",
});
console.log("ERRORS");
console.log(errors.ndjson);
const formulaErrorLines = (errors.ndjson ?? "")
  .split(/\r?\n/)
  .map((line) => line.trim())
  .filter((line) => line.length > 0)
  .filter((line) => {
    try {
      return JSON.parse(line).kind !== "notice";
    } catch {
      return true;
    }
  });
if (formulaErrorLines.length > 0) {
  throw new Error(`Workbook still contains formula errors: ${formulaErrorLines.join("\n")}`);
}

for (const [sheetName, fileName] of [
  ["真机验收表", "preview_acceptance.png"],
  ["统计与说明", "preview_summary.png"],
]) {
  const preview = await workbook.render({
    sheetName,
    autoCrop: "all",
    scale: 1,
    format: "png",
  });
  await fs.writeFile(`${outputDir}/${fileName}`, new Uint8Array(await preview.arrayBuffer()));
}

const output = await SpreadsheetFile.exportXlsx(workbook);
await output.save(outputPath);
console.log(`EXPORTED=${outputPath}`);

const saved = await SpreadsheetFile.importXlsx(await FileBlob.load(outputPath));
saved.recalculate();
const savedErrors = await saved.inspect({
  kind: "match",
  searchTerm: "#REF!|#DIV/0!|#VALUE!|#NAME\\?|#N/A|#NUM!|#NULL!|#SPILL!|#CALC!",
  options: { useRegex: true, maxResults: 100 },
  summary: "saved acceptance workbook formula error scan",
});
console.log("SAVED_ERRORS");
console.log(savedErrors.ndjson);
const savedFormulaErrorLines = (savedErrors.ndjson ?? "")
  .split(/\r?\n/)
  .map((line) => line.trim())
  .filter((line) => line.length > 0)
  .filter((line) => {
    try {
      return JSON.parse(line).kind !== "notice";
    } catch {
      return true;
    }
  });
if (savedFormulaErrorLines.length > 0) {
  throw new Error(`Exported workbook contains formula errors: ${savedFormulaErrorLines.join("\n")}`);
}
