"""手动下载并校验 Vosk 中文小模型。

用法：.venv\\Scripts\\python.exe -m app.download_model
会下载、校验 zip 完整性，确认关键文件齐全后再解压。
"""
import sys
import zipfile
from urllib.request import urlretrieve

from . import config


def report(block_num, block_size, total):
    downloaded = block_num * block_size
    pct = min(100, downloaded * 100 // total) if total else 0
    sys.stdout.write(f"\r下载中：{pct:3d}%  {downloaded/1e6:.1f}MB")
    sys.stdout.flush()


def main() -> int:
    root = config.SAFE_MODELS_DIR
    root.mkdir(parents=True, exist_ok=True)
    zip_path = root / "vosk-small-cn.zip"

    print(f"下载 {config.VOSK_SMALL_CN_URL}")
    urlretrieve(config.VOSK_SMALL_CN_URL, zip_path, reporthook=report)
    print("\n下载完成，正在校验...")

    try:
        with zipfile.ZipFile(zip_path) as zf:
            bad = zf.testzip()
            if bad:
                print(f"zip 损坏，首个坏文件：{bad}")
                return 1
            names = zf.namelist()
            # small-cn-0.22 采用 HCLr.fst + Gr.fst 组合，无独立 words.txt
            required = ["am/final.mdl", "conf/mfcc.conf", "graph/HCLr.fst",
                        "graph/Gr.fst", "graph/disambig_tid.int", "ivector/final.ie"]
            for req in required:
                if not any(n.endswith(req) for n in names):
                    print(f"zip 中缺少关键文件：{req}")
                    return 1
            print("校验通过，正在解压...")
            zf.extractall(root)
    finally:
        zip_path.unlink(missing_ok=True)

    print("模型准备完成：", root)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
