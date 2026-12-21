import subprocess, os, json, re
from pypdf import PdfReader
import render as R
HERE = os.path.dirname(os.path.abspath(__file__))
CHROME = r"C:\Program Files\Google\Chrome\Application\chrome.exe"
PDF = os.path.abspath(os.path.join(HERE, "..", "LELAM28_Requirements_and_Gameplay_v1.0.pdf"))
PJ = os.path.join(HERE, "pages.json")

def print_pdf():
    subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--no-pdf-header-footer", "--allow-file-access-from-files",
                    "--print-to-pdf=" + PDF, "file:///" + os.path.join(HERE, "doc.html").replace("\\", "/")], check=True, timeout=170, capture_output=True)

def find_pages():
    r = PdfReader(PDF); texts = [(p.extract_text() or "") for p in r.pages]
    norm = lambda s: re.sub(r"\s+", " ", s)
    res = {}
    start = next(i for i, tx in enumerate(texts) if "is a card game for four players" in norm(tx))
    for lvl, t in R.TOC:
        for i, tx in enumerate(texts):
            if i < start: continue
            if norm(t) in norm(tx): res[t] = i + 1; break
    return res, len(texts)

pages = {}
for rnd in range(3):
    open(os.path.join(HERE, "doc.html"), "w", encoding="utf-8").write(R.build_html(pages))
    print_pdf()
    new, n = find_pages()
    print("round", rnd, "pages", n, "headings found", len(new), "of", len(R.TOC))
    if new == pages: break
    pages = new
json.dump(pages, open(PJ, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
R.build_docx(os.path.join(R.OUTDIR, "LELAM28_Requirements_and_Gameplay_v1.0.docx"), pages)
print("done; missing:", [t for _, t in R.TOC if t not in pages])
