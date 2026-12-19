"""
Builds the archive fixtures used by the automated tests (tests/ZipMaster.Core.Tests/Fixtures).
Archives in other formats are produced with the reference tools (7-Zip, RAR, GNU tar, gzip, bzip2, xz,
Info-ZIP) so that ZIPMASTER is tested against files made by other programs.

Requires (Linux): p7zip-full, rar, tar, gzip, bzip2, xz-utils, zip, python3
Usage: python3 build/make_fixtures.py
"""
import hashlib
import io
import json
import os
import random
import shutil
import subprocess
import tarfile
import tempfile
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "tests", "ZipMaster.Core.Tests", "Fixtures")
PASSWORD = "Fixture#1"


def run(args, cwd):
    subprocess.run(args, cwd=cwd, check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)


def build_source(base):
    src = os.path.join(base, "fixture-src")
    os.makedirs(os.path.join(src, "docs"), exist_ok=True)
    os.makedirs(os.path.join(src, "empty"), exist_ok=True)
    with open(os.path.join(src, "readme.txt"), "w", encoding="utf-8") as f:
        f.write("ZIPMASTER fixture\n" * 200)
    with open(os.path.join(src, "docs", "report.csv"), "w", encoding="utf-8") as f:
        f.write("id,name,value\n" + "".join(f"{i},item{i},{i * 3.5}\n" for i in range(400)))
    with open(os.path.join(src, "docs", "notes ü 文件 नमस्ते.txt"), "w", encoding="utf-8") as f:
        f.write("Unicode file name test — ü 文件 नमस्ते\n")
    rnd = random.Random(7)
    with open(os.path.join(src, "data.bin"), "wb") as f:
        f.write(bytes(rnd.getrandbits(8) for _ in range(20000)))
    return src


def manifest(src):
    result = {}
    for dirpath, _, files in os.walk(src):
        for name in files:
            full = os.path.join(dirpath, name)
            rel = os.path.relpath(full, os.path.dirname(src)).replace(os.sep, "/")
            with open(full, "rb") as f:
                result[rel] = hashlib.sha256(f.read()).hexdigest().upper()
    return result


def main():
    if os.path.isdir(OUT):
        shutil.rmtree(OUT)
    os.makedirs(OUT)
    base = tempfile.mkdtemp()
    try:
        src = build_source(base)
        with open(os.path.join(OUT, "manifest.json"), "w", encoding="utf-8") as f:
            json.dump(manifest(src), f, indent=2, ensure_ascii=False)

        out = lambda name: os.path.join(OUT, name)
        # 7-Zip
        run(["7z", "a", "-t7z", "-mx=7", out("sample.7z"), "fixture-src"], base)
        run(["7z", "a", "-t7z", f"-p{PASSWORD}", "-mhe=on", out("sample-encrypted.7z"), "fixture-src"], base)
        # ZIP made by other tools: WinZip-compatible AES (7-Zip) and legacy ZipCrypto (Info-ZIP)
        run(["7z", "a", "-tzip", "-mem=AES256", f"-p{PASSWORD}", out("sample-7zip-aes.zip"), "fixture-src"], base)
        run(["zip", "-r", "-q", "-P", PASSWORD, out("sample-infozip-zipcrypto.zip"), "fixture-src"], base)
        run(["zip", "-r", "-q", out("sample-infozip.zip"), "fixture-src"], base)
        # RAR 5 and RAR 4, plain and encrypted
        run(["rar", "a", "-r", "-ma5", "-idq", out("sample.rar"), "fixture-src"], base)
        run(["rar", "a", "-r", "-ma5", "-idq", f"-p{PASSWORD}", out("sample-encrypted.rar"), "fixture-src"], base)
        # TAR family
        run(["tar", "-cf", out("sample.tar"), "fixture-src"], base)
        run(["tar", "-czf", out("sample.tar.gz"), "fixture-src"], base)
        run(["tar", "-cjf", out("sample.tar.bz2"), "fixture-src"], base)
        run(["tar", "-cJf", out("sample.tar.xz"), "fixture-src"], base)
        # Single compressed files
        single = os.path.join(base, "single.txt")
        with open(single, "w", encoding="utf-8") as f:
            f.write("single compressed file\n" * 300)
        for tool, ext in [("gzip", ".gz"), ("bzip2", ".bz2"), ("xz", ".xz")]:
            subprocess.run([tool, "-k", "-f", single], check=True)
            shutil.move(single + ext, out("single.txt" + ext))

        # Malicious ZIP ("Zip Slip"): entries that try to escape the destination folder
        with zipfile.ZipFile(out("zip-slip.zip"), "w") as z:
            z.writestr("safe/ok.txt", "safe")
            z.writestr("../evil.txt", "evil")
            z.writestr("../../evil2.txt", "evil")
            z.writestr("/abs-evil.txt", "evil")
            z.writestr("C:/Windows/evil3.txt", "evil")
            z.writestr("safe/../../evil4.txt", "evil")
            info = zipfile.ZipInfo("..\\backslash-evil.txt")
            z.writestr(info, "evil")
            z.writestr("con.txt", "reserved device name")
            z.writestr("bad:name?.txt", "invalid characters")

        # Malicious TAR: symbolic and hard links must never be extracted
        with tarfile.open(out("links.tar"), "w") as t:
            data = b"regular file"
            ti = tarfile.TarInfo("regular.txt")
            ti.size = len(data)
            t.addfile(ti, io.BytesIO(data))
            link = tarfile.TarInfo("passwd-link")
            link.type = tarfile.SYMTYPE
            link.linkname = "/etc/passwd"
            t.addfile(link)
            hard = tarfile.TarInfo("hard-link")
            hard.type = tarfile.LNKTYPE
            hard.linkname = "regular.txt"
            t.addfile(hard)
            dotdot = tarfile.TarInfo("../tar-evil.txt")
            dotdot.size = 4
            t.addfile(dotdot, io.BytesIO(b"evil"))
        print("Fixtures written to", OUT)
    finally:
        shutil.rmtree(base, ignore_errors=True)


if __name__ == "__main__":
    main()
