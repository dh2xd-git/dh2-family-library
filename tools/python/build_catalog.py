#!/usr/bin/env python3
"""
dh2 Family Library — build_catalog.py

Đọc thư mục export (do lệnh Revit ExportLibraryCommand tạo), sinh:
  docs/catalog.json            danh sách family cho trang web
  docs/thumbs/<id>.png         ảnh đại diện
  docs/models/<xx>/<id>/<i>.obj  hình học cố định (chỉ family KHÔNG có builder tham số)
và (tuỳ chọn --upload) đưa file .rfa lên GitHub Releases bằng GitHub CLI (gh).

Mỗi Release chứa tối đa 1000 file, nên family được chia vào các release lib-001, lib-002...
Id/asset của family đã có giữ nguyên giữa các lần chạy; chỉ upload file mới hoặc đã đổi (so sha1).

Ví dụ:
  python build_catalog.py --export D:/dh2-library/export --rfa D:/dh2-library/rfa ^
         --docs ../../docs --repo ten-ban/dh2-family-library --upload
"""
import argparse, json, re, shutil, subprocess, sys, tempfile
from pathlib import Path

PER_RELEASE = 900          # để dư chỗ dưới giới hạn 1000 asset/release
UPLOAD_CHUNK = 20


def load_json(p, default):
    p = Path(p)
    return json.loads(p.read_text(encoding="utf-8")) if p.exists() else default


def gh(*args, check=True):
    r = subprocess.run(["gh", *args], capture_output=True, text=True, encoding="utf-8")
    if check and r.returncode != 0:
        sys.exit(f"gh {' '.join(args[:3])} … lỗi:\n{r.stderr}")
    return r


def match_rule(rules, file_name):
    for r in rules:
        if re.search(r["match"], file_name, re.IGNORECASE):
            return r
    return None


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--export", required=True, help="thư mục export từ Revit")
    ap.add_argument("--rfa", required=True, help="thư mục gốc chứa .rfa (SourceDir trong Revit)")
    ap.add_argument("--docs", default="docs", help="thư mục web (GitHub Pages)")
    ap.add_argument("--repo", required=True, help="owner/repo trên GitHub")
    ap.add_argument("--builders", default=str(Path(__file__).resolve().parents[2] / "docs" / "builders.json"))
    ap.add_argument("--name", default="dh2 Family Library")
    ap.add_argument("--upload", action="store_true", help="upload .rfa lên GitHub Releases bằng gh")
    a = ap.parse_args()

    export, rfa_root, docs = Path(a.export), Path(a.rfa), Path(a.docs)
    cfg = load_json(a.builders, {"rules": [], "category_names": {}})
    old = {f["id"]: f for f in load_json(docs / "catalog.json", {"families": []})["families"]}

    # giữ release cũ cho id cũ; id mới xếp vào release còn chỗ
    used = {}
    for f in old.values():
        tag = f.get("asset", "").split("/")[0]
        if tag:
            used[tag] = used.get(tag, 0) + 1

    def next_tag():
        i = 1
        while used.get(f"lib-{i:03d}", 0) >= PER_RELEASE:
            i += 1
        tag = f"lib-{i:03d}"
        used[tag] = used.get(tag, 0) + 1
        return tag

    (docs / "thumbs").mkdir(parents=True, exist_ok=True)
    families, to_upload = [], {}
    metas = sorted(export.glob("*/meta.json"))
    for n, mp in enumerate(metas, 1):
        m = json.loads(mp.read_text(encoding="utf-8"))
        src_dir, fid = mp.parent, m["id"]
        prev = old.get(fid)
        tag = prev["asset"].split("/")[0] if prev and not str(prev.get("asset", "")).startswith("http") else next_tag()
        rule = match_rule(cfg["rules"], m["file"])
        e = {
            "id": fid, "name": m["name"], "file": m["file"],
            "cat": cfg["category_names"].get(m["category"], m["category"] or "Khác"),
            "brand": m["brand"], "ver": str(m["revit"]), "size_kb": m["size_kb"],
            "asset": f"{tag}/{fid}.rfa", "sha1": m["sha1"], "types": [],
        }
        parts = m["rel"].split("/")
        if len(parts) > 2:   # rfa/<Hãng>/<thư mục>/.../file.rfa  -> thư mục trên web
            e["path"] = "/".join(parts[1:-1])
            e["cat"] = parts[1]
        if prev and prev.get("moved") and prev.get("path"):   # admin đã kéo sang thư mục khác trên web -> giữ
            e["path"], e["cat"], e["moved"] = prev["path"], prev.get("cat", e["cat"]), True
        shard = fid[-2:]
        for i, t in enumerate(m["types"]):
            if rule:  # family tham số: đổi tên tham số Revit -> khoá builder
                inv = {rv: key for key, rv in rule["map"].items()}
                v = {inv[k]: val for k, val in t["v"].items() if k in inv}
                e["types"].append({"name": t["name"], "v": v})
            else:     # family cố định: hiện OBJ + thông số chỉ đọc
                v = {k: val for k, val in t["v"].items() if isinstance(val, (int, float, bool, str))}
                te = {"name": t["name"], "v": v}
                if "obj" in t:
                    dst = docs / "models" / shard / fid / t["obj"]
                    dst.parent.mkdir(parents=True, exist_ok=True)
                    shutil.copy2(src_dir / t["obj"], dst)
                    te["model"] = dst.relative_to(docs).as_posix()
                e["types"].append(te)
            if i == 0 and "png" in t:
                shutil.copy2(src_dir / t["png"], docs / "thumbs" / f"{fid}.png")
                e["thumb"] = f"thumbs/{fid}.png"
        if m.get("morph") and (src_dir / m["morph"]).exists():   # builder tự động
            dst = docs / "models" / shard / fid / "morph.json"
            dst.parent.mkdir(parents=True, exist_ok=True)
            shutil.copy2(src_dir / m["morph"], dst)
            e["morph"] = dst.relative_to(docs).as_posix()
        if rule:
            e["builder"] = rule["builder"]
            if any(k != v for k, v in rule["map"].items()):
                e["map"] = rule["map"]
        families.append(e)
        if not prev or prev.get("sha1") != m["sha1"]:
            to_upload.setdefault(tag, []).append((rfa_root / m["rel"], f"{fid}.rfa"))
        if n % 500 == 0:
            print(f"  {n}/{len(metas)}")

    # giữ family đã upload thẳng từ Revit (lệnh Upload to dh2 Library) mà không có trong thư mục export
    built = {f["id"] for f in families}
    kept = [f for fid, f in old.items() if fid not in built]
    families.extend(kept)
    if kept:
        print(f"giữ nguyên {len(kept)} family upload từ Revit")

    catalog = {
        "name": a.name,
        "release_base": f"https://github.com/{a.repo}/releases/download/",
        "families": families,
    }
    (docs / "catalog.json").write_text(json.dumps(catalog, ensure_ascii=False, separators=(",", ":")), encoding="utf-8")
    (docs / ".nojekyll").touch()
    print(f"catalog.json: {len(families)} family · cần upload: {sum(map(len, to_upload.values()))} file .rfa")

    if not a.upload:
        print("Chạy lại với --upload để đưa .rfa lên GitHub Releases.")
        return
    for tag, files in sorted(to_upload.items()):
        if gh("release", "view", tag, "--repo", a.repo, check=False).returncode != 0:
            gh("release", "create", tag, "--repo", a.repo, "--title", f"{a.name} {tag}", "--notes", "Family .rfa cho dh2 Family Library")
        with tempfile.TemporaryDirectory() as tmp:
            staged = []
            for src, asset in files:  # đổi tên thành id ASCII để URL ổn định
                dst = Path(tmp) / asset
                shutil.copy2(src, dst)
                staged.append(str(dst))
            for i in range(0, len(staged), UPLOAD_CHUNK):
                gh("release", "upload", tag, *staged[i:i + UPLOAD_CHUNK], "--repo", a.repo, "--clobber")
                print(f"  {tag}: {min(i + UPLOAD_CHUNK, len(staged))}/{len(staged)}")
    print("Xong. Commit + push thư mục docs để cập nhật web.")


if __name__ == "__main__":
    main()
