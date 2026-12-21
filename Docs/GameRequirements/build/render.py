import os, re, sys, json, html as htmlmod
from PIL import Image
from dsl import BLOCKS
import content1, content2, content3

HERE = os.path.dirname(os.path.abspath(__file__))
IMG = os.path.join(HERE, "img")
OUTDIR = os.path.abspath(os.path.join(HERE, ".."))
TITLE = "LELAM 28 (Kerala 28)"
SUB = "Card Game Requirements and Gameplay Documentation"
VERSION = "1.0"
DATE = "21 December 2026"
BURG = "5A1228"; GOLD = "C9A24B"; TEAL = "14776F"; INK = "2B2327"; GREY = "6F666A"
STATUS_COL = {"Implemented": ("E3F1E6", "1E6B34"), "To confirm": ("FFF1D6", "8A5A00"), "Planned": ("E1ECF7", "1F4E7A"),
              "Pending": ("ECE9EA", "55494E"), "Built": ("FFF1D6", "8A5A00")}

def status_style(text):
    t = text.replace("**", "")
    if t.startswith("Planned"): return STATUS_COL["Planned"]
    if "pending" in t.lower() or t.startswith("Pending"): return STATUS_COL["Pending"] if t.startswith("Pending") else STATUS_COL["To confirm"]
    if "to confirm" in t.lower() or t.startswith("Built"): return STATUS_COL["To confirm"]
    if t.startswith("Implemented"): return STATUS_COL["Implemented"]
    return None

# ---- numbering pass: headings and figures ----
def number_blocks():
    out = []; h1n = h2n = 0; fig = 0; toc = []
    for b in BLOCKS:
        k = b[0]
        if k == "h1":
            h1n += 1; h2n = 0
            title = b[1]
            label = title if title.startswith("Appendix") else "%d  %s" % (h1n, title)
            out.append(("h1", label)); toc.append((1, label))
        elif k == "h2":
            h2n += 1; label = "%d.%d  %s" % (h1n, h2n, b[1]); out.append(("h2", label)); toc.append((2, label))
        elif k == "figs":
            items = []
            for name, cap in b[1]["items"]:
                fig += 1; items.append((name, "Figure %d. %s" % (fig, cap)))
            out.append(("figs", dict(items=items, w=b[1]["w"])))
        else:
            out.append(b)
    return out, toc

NB, TOC = number_blocks()

def img_size(name):
    im = Image.open(os.path.join(IMG, name + ".jpg")); return im.size

# ---- inline markup ----
def runs(text):
    """split '**bold**' into [(text, bold)]"""
    parts = re.split(r"(\*\*.+?\*\*)", text)
    return [(p[2:-2], True) if p.startswith("**") and p.endswith("**") else (p, False) for p in parts if p]

# =================================================================== HTML (PDF)
CSS = """
@page { size: A4; margin: 20mm 18mm 20mm 18mm; @bottom-center { content: "LELAM 28 \\2013  Requirements and Gameplay Documentation   |   Page " counter(page) " of " counter(pages); font: 8.5pt Calibri, sans-serif; color: #6F666A; } }
@page :first { margin: 0; @bottom-center { content: none; } }
* { box-sizing: border-box; }
body { font-family: Calibri, 'Segoe UI', sans-serif; font-size: 10.5pt; line-height: 1.38; color: #2B2327; margin: 0; }
h1 { font-family: Georgia, serif; font-size: 21pt; color: #5A1228; border-bottom: 2.5px solid #C9A24B; padding-bottom: 4px; margin: 0 0 10px; page-break-before: always; break-after: avoid; }
h1.first { page-break-before: auto; }
h2 { font-family: Georgia, serif; font-size: 14.5pt; color: #5A1228; margin: 20px 0 6px; break-after: avoid; }
h3 { font-size: 11.5pt; color: #14776F; margin: 14px 0 4px; break-after: avoid; }
p { margin: 5px 0 7px; }
ul, ol { margin: 4px 0 8px; padding-left: 22px; } li { margin: 2px 0; }
table { border-collapse: collapse; width: 100%; margin: 8px 0 12px; font-size: 9.8pt; }
table.small { font-size: 9pt; }
th { background: #5A1228; color: #fff; text-align: left; padding: 5px 7px; font-weight: 700; }
td { border: 1px solid #D9CFC8; padding: 4px 7px; vertical-align: top; }
table.keep { break-inside: avoid; } tr { break-inside: avoid; } thead { display: table-header-group; }
tr:nth-child(even) td { background: #FAF6F2; }
.fig { break-inside: avoid; margin: 10px 0 12px; }
.figrow { display: flex; justify-content: center; gap: 14px; align-items: flex-start; }
.figitem { text-align: center; } .figitem img { display: block; margin: 0 auto; max-width: 100%; }
.cap { font-size: 8.5pt; color: #6F666A; font-style: italic; margin-top: 4px; text-align: left; }
.note { border-left: 5px solid #C9A24B; background: #FBF4E4; padding: 6px 10px; margin: 9px 0; break-inside: avoid; }
.note.tip { border-color: #14776F; background: #E6F3F1; } .note.warn { border-color: #B34A3A; background: #FBEAE6; }
.note b.t { display: block; font-size: 9pt; letter-spacing: .06em; text-transform: uppercase; }
.cover { height: 297mm; width: 210mm; background: #5A1228; color: #fff; padding: 38mm 24mm; page-break-after: always; position: relative; }
.cover .bar { width: 70mm; height: 5px; background: #C9A24B; margin: 12px 0 18px; }
.cover h1 { font-size: 40pt; color: #fff; border: none; margin: 0; padding: 0; page-break-before: auto; line-height: 1.1; }
.cover .sub { font-family: Georgia, serif; font-size: 20pt; color: #E9D7A6; line-height: 1.25; }
.cover table { width: 125mm; margin-top: 40mm; font-size: 10.5pt; } .cover td { background: transparent !important; border: none; border-bottom: 1px solid rgba(255,255,255,.25); color: #fff; padding: 6px 4px; }
.cover td:first-child { color: #E9D7A6; width: 38mm; }
.cover .foot { position: absolute; bottom: 20mm; left: 24mm; right: 24mm; font-size: 9.5pt; color: #E9D7A6; }
.toc h1 { page-break-before: auto; } .toc .row { display: flex; align-items: baseline; margin: 2px 0; } .toc .l1 { font-weight: 700; margin-top: 7px; font-size: 11pt; }
.toc .l2 { padding-left: 16px; font-size: 10pt; } .toc .dots { flex: 1; border-bottom: 1px dotted #9d9296; margin: 0 5px; transform: translateY(-3px); }
"""

def esc(t): return htmlmod.escape(t)
def rich(text): return "".join("<b>%s</b>" % esc(t) if b else esc(t) for t, b in runs(text))

def build_html(pages=None):
    pages = pages or {}
    o = ["<!doctype html><html><head><meta charset='utf-8'><title>%s</title><style>%s</style></head><body>" % (TITLE, CSS)]
    o.append("<div class='cover'><div style='color:#E9D7A6;letter-spacing:.2em;font-size:11pt'>PRODUCT REQUIREMENTS</div><div class='bar'></div><h1>LELAM 28<br><span style='font-size:26pt'>(Kerala 28)</span></h1><div class='sub'>%s</div>" % (SUB,))
    o.append("<table><tr><td>Version</td><td>%s</td></tr><tr><td>Date</td><td>%s</td></tr><tr><td>Product</td><td>Bid Royale 28 (start screen: LELAM), Android</td></tr><tr><td>Prepared for</td><td>Management and stakeholders</td></tr><tr><td>Status</td><td>Draft for review</td></tr></table>" % (VERSION, DATE))
    o.append("<div class='foot'>Screenshots in this document were captured from the real game running on an Android phone.</div></div>")
    o.append("<div class='toc'><h1 class='first' style='page-break-before:auto'>Contents</h1>")
    for lvl, t in TOC:
        pg = pages.get(t, "")
        o.append("<div class='row l%d'><span>%s</span><span class='dots'></span><span>%s</span></div>" % (lvl, esc(t), pg))
    o.append("</div>")
    for b in NB:
        k = b[0]
        if k == "h1": o.append("<h1>%s</h1>" % esc(b[1]))
        elif k == "h2": o.append("<h2>%s</h2>" % esc(b[1]))
        elif k == "h3": o.append("<h3>%s</h3>" % esc(b[1]))
        elif k == "p": o.append("<p>%s</p>" % rich(b[1]))
        elif k == "ul": o.append("<ul>%s</ul>" % "".join("<li>%s</li>" % rich(i) for i in b[1]))
        elif k == "ol": o.append("<ol>%s</ol>" % "".join("<li>%s</li>" % rich(i) for i in b[1]))
        elif k == "table":
            d = b[1]; cls = " class='%s'" % (("small " if d["small"] else "") + ("keep" if len(d["rows"]) <= 9 else ""))
            ws = d["widths"] or [1 / len(d["head"])] * len(d["head"])
            o.append("<table%s><thead><tr>%s</tr></thead><tbody>" % (cls, "".join("<th style='width:%.1f%%'>%s</th>" % (w * 100, esc(h)) for h, w in zip(d["head"], ws))))
            for r in d["rows"]:
                cells = []
                for ci, c in enumerate(r):
                    st = status_style(c) if d["status_col"] == ci else None
                    sty = " style='background:#%s;color:#%s;font-weight:700'" % st if st else ""
                    cells.append("<td%s>%s</td>" % (sty, rich(c)))
                o.append("<tr>%s</tr>" % "".join(cells))
            o.append("</tbody></table>")
        elif k == "figs":
            d = b[1]; n = len(d["items"]); w = d["w"] or (16 / n - 0.4 if n > 1 else 7)
            o.append("<div class='fig'><div class='figrow'>")
            for name, cap in d["items"]:
                o.append("<div class='figitem' style='width:%.2fcm'><img src='img/%s.jpg' style='width:%.2fcm'><div class='cap'>%s</div></div>" % (w, name, w, esc(cap)))
            o.append("</div></div>")
        elif k == "note":
            d = b[1]; t = d["title"] or {"note": "Note", "tip": "Tip", "warn": "Attention"}[d["kind"]]
            o.append("<div class='note %s'><b class='t'>%s</b>%s</div>" % (d["kind"], esc(t), rich(d["text"])))
    o.append("</body></html>")
    return "\n".join(o)

# =================================================================== DOCX
from docx import Document
from docx.shared import Pt, Cm, RGBColor, Emu
from docx.enum.text import WD_ALIGN_PARAGRAPH, WD_TAB_ALIGNMENT, WD_TAB_LEADER, WD_BREAK
from docx.enum.table import WD_TABLE_ALIGNMENT
from docx.oxml.ns import qn
from docx.oxml import OxmlElement

def rgb(h): return RGBColor.from_string(h)

def shade(cell, fill):
    tcPr = cell._tc.get_or_add_tcPr(); sh = OxmlElement("w:shd")
    sh.set(qn("w:val"), "clear"); sh.set(qn("w:color"), "auto"); sh.set(qn("w:fill"), fill); tcPr.append(sh)

def cell_borders(cell, color="D9CFC8", sz=4, sides=("top", "left", "bottom", "right")):
    tcPr = cell._tc.get_or_add_tcPr(); b = OxmlElement("w:tcBorders")
    for s in sides:
        e = OxmlElement("w:" + s); e.set(qn("w:val"), "single"); e.set(qn("w:sz"), str(sz)); e.set(qn("w:color"), color); b.append(e)
    tcPr.append(b)

def cell_margins(cell, top=50, bottom=50, left=90, right=90):
    tcPr = cell._tc.get_or_add_tcPr(); m = OxmlElement("w:tcMar")
    for k, v in (("top", top), ("left", left), ("bottom", bottom), ("right", right)):
        e = OxmlElement("w:" + k); e.set(qn("w:w"), str(v)); e.set(qn("w:type"), "dxa"); m.append(e)
    tcPr.append(m)

def no_split(row):
    trPr = row._tr.get_or_add_trPr(); e = OxmlElement("w:cantSplit"); trPr.append(e)

def repeat_header(row):
    trPr = row._tr.get_or_add_trPr(); e = OxmlElement("w:tblHeader"); trPr.append(e)

def set_col_widths(table, widths_cm):
    table.autofit = False
    tblPr = table._tbl.tblPr
    lay = OxmlElement("w:tblLayout"); lay.set(qn("w:type"), "fixed"); tblPr.append(lay)
    for row in table.rows:
        for i, w in enumerate(widths_cm):
            row.cells[i].width = Cm(w)
    grid = table._tbl.tblGrid
    for i, gc in enumerate(grid.findall(qn("w:gridCol"))):
        gc.set(qn("w:w"), str(int(widths_cm[i] / 2.54 * 1440)))

def add_runs(par, text, size=None, color=None, bold_all=False, italic=False):
    for t, b in runs(text):
        r = par.add_run(t); r.bold = b or bold_all; r.italic = italic
        if size: r.font.size = Pt(size)
        if color: r.font.color.rgb = rgb(color)

def add_field(par, instr, size=8.5, color=GREY):
    r = par.add_run(); r.font.size = Pt(size); r.font.color.rgb = rgb(color)
    for typ in ("begin", None, "separate", "txt", "end"):
        if typ is None:
            it = OxmlElement("w:instrText"); it.set(qn("xml:space"), "preserve"); it.text = " %s " % instr; r._r.append(it)
        elif typ == "txt":
            t = OxmlElement("w:t"); t.text = "1"; r._r.append(t)
        else:
            fc = OxmlElement("w:fldChar"); fc.set(qn("w:fldCharType"), typ); r._r.append(fc)

def bookmark(par, name, idn):
    s = OxmlElement("w:bookmarkStart"); s.set(qn("w:id"), str(idn)); s.set(qn("w:name"), name)
    e = OxmlElement("w:bookmarkEnd"); e.set(qn("w:id"), str(idn))
    par._p.insert(1 if par._p.pPr is not None else 0, s); par._p.append(e)


ORDER = {
 "tcPr": "cnfStyle tcW gridSpan hMerge vMerge tcBorders shd noWrap tcMar textDirection tcFitText vAlign hideMark".split(),
 "tblPr": "tblStyle tblpPr tblOverlap bidiVisual tblStyleRowBandSize tblStyleColBandSize tblW jc tblCellSpacing tblInd tblBorders shd tblLayout tblCellMar tblLook tblCaption tblDescription".split(),
 "pPr": "pStyle keepNext keepLines pageBreakBefore framePr widowControl numPr suppressLineNumbers pBdr shd tabs suppressAutoHyphens kinsoku wordWrap overflowPunct topLinePunct autoSpaceDE autoSpaceDN bidi adjustRightInd snapToGrid spacing ind contextualSpacing mirrorIndents suppressOverlap jc textDirection textAlignment textboxTightWrap outlineLvl divId cnfStyle rPr sectPr pPrChange".split(),
 "settings": "writeProtection view zoom removePersonalInformation removeDateAndTime doNotDisplayPageBoundaries displayBackgroundShape printPostScriptOverText printFractionalCharacterWidth printFormsData embedTrueTypeFonts embedSystemFonts saveSubsetFonts saveFormsData mirrorMargins alignBordersAndEdges bordersDoNotSurroundHeader bordersDoNotSurroundFooter gutterAtTop hideSpellingErrors hideGrammaticalErrors activeWritingStyle proofState formsDesign attachedTemplate linkStyles stylePaneFormatFilter stylePaneSortMethod documentType mailMerge revisionView trackRevisions doNotTrackMoves doNotTrackFormatting documentProtection autoFormatOverride styleLockTheme styleLockQFSet defaultTabStop autoHyphenation consecutiveHyphenLimit hyphenationZone doNotHyphenateCaps showEnvelope summaryLength clickAndTypeStyle defaultTableStyle evenAndOddHeaders bookFoldRevPrinting bookFoldPrinting bookFoldPrintingSheets drawingGridHorizontalSpacing drawingGridVerticalSpacing displayHorizontalDrawingGridEvery displayVerticalDrawingGridEvery doNotUseMarginsForDrawingGridOrigin drawingGridHorizontalOrigin drawingGridVerticalOrigin doNotShadeFormData noPunctuationKerning characterSpacingControl printTwoOnOne strictFirstAndLastChars noLineBreaksAfter noLineBreaksBefore savePreviewPicture doNotValidateAgainstSchema saveInvalidXml ignoreMixedContent alwaysShowPlaceholderText doNotDemarcateInvalidXml saveXmlDataOnly useXSLTWhenSaving saveThroughXslt showXMLTags alwaysMergeEmptyNamespace updateFields hdrShapeDefaults footnotePr endnotePr compat docVars rsids mathPr attachedSchema themeFontLang clrSchemeMapping doNotIncludeSubdocsInStats doNotAutoCompressPictures forceUpgrade captions readModeInkLockDown smartTagType schemaLibrary shapeDefaults doNotEmbedSmartTags decimalSymbol listSeparator".split(),
}
def fix_order(root):
    W = "{http://schemas.openxmlformats.org/wordprocessingml/2006/main}"
    for tag, order in ORDER.items():
        idx = {n: i for i, n in enumerate(order)}
        for el in root.iter(W + tag):
            kids = list(el)
            kids.sort(key=lambda k: idx.get(k.tag.replace(W, ""), 999))
            for k in kids: el.remove(k)
            for k in kids: el.append(k)

def build_docx(path, pages):
    doc = Document()
    sec = doc.sections[0]
    sec.page_width = Cm(21); sec.page_height = Cm(29.7)
    sec.left_margin = sec.right_margin = Cm(2.0); sec.top_margin = Cm(2.0); sec.bottom_margin = Cm(2.0)
    sec.different_first_page_header_footer = True
    TW = 17.0  # text width cm
    st = doc.styles
    n = st["Normal"]; n.font.name = "Calibri"; n.font.size = Pt(10.5); n.font.color.rgb = rgb(INK)
    n.element.rPr.rFonts.set(qn("w:eastAsia"), "Calibri")
    n.paragraph_format.space_after = Pt(5); n.paragraph_format.line_spacing = 1.12
    for name, size, col, before, after in (("Heading 1", 21, BURG, 0, 8), ("Heading 2", 14.5, BURG, 16, 5), ("Heading 3", 11.5, TEAL, 11, 3)):
        h = st[name]; h.font.name = "Georgia" if name != "Heading 3" else "Calibri"; h.font.size = Pt(size); h.font.bold = True
        h.font.color.rgb = rgb(col); h.paragraph_format.space_before = Pt(before); h.paragraph_format.space_after = Pt(after)
        h.paragraph_format.keep_with_next = True
        rf = h.element.rPr.rFonts; rf.set(qn("w:ascii"), h.font.name); rf.set(qn("w:hAnsi"), h.font.name); rf.set(qn("w:eastAsia"), h.font.name)
        for a in ("w:asciiTheme", "w:hAnsiTheme", "w:eastAsiaTheme", "w:cstheme"):
            if rf.get(qn(a)) is not None: del rf.attrib[qn(a)]
    # H1 bottom border + page break before
    h1 = st["Heading 1"]; pPr = h1.element.get_or_add_pPr()
    bd = OxmlElement("w:pBdr"); b = OxmlElement("w:bottom"); b.set(qn("w:val"), "single"); b.set(qn("w:sz"), "14"); b.set(qn("w:space"), "3"); b.set(qn("w:color"), GOLD); bd.append(b); pPr.append(bd)
    h1.paragraph_format.page_break_before = True
    for name in ("List Bullet", "List Number"):
        s = st[name]; s.font.name = "Calibri"; s.font.size = Pt(10.5); s.paragraph_format.space_after = Pt(2)
    # TOC styles
    from docx.enum.style import WD_STYLE_TYPE
    for lvl, ind, bold in ((1, 0, True), (2, 0.5, False)):
        s = st.add_style("toc %d" % lvl, WD_STYLE_TYPE.PARAGRAPH); s.base_style = st["Normal"]
        s.paragraph_format.left_indent = Cm(ind); s.paragraph_format.space_after = Pt(1); s.paragraph_format.space_before = Pt(5 if lvl == 1 else 0)
        s.font.bold = bold; s.font.size = Pt(11 if lvl == 1 else 10)
        s.paragraph_format.tab_stops.add_tab_stop(Cm(TW), WD_TAB_ALIGNMENT.RIGHT, WD_TAB_LEADER.DOTS)

    # footer
    fp = sec.footer.paragraphs[0]; fp.alignment = WD_ALIGN_PARAGRAPH.CENTER
    r = fp.add_run("LELAM 28 \u2013 Requirements and Gameplay Documentation   |   Page "); r.font.size = Pt(8.5); r.font.color.rgb = rgb(GREY)
    add_field(fp, "PAGE"); r = fp.add_run(" of "); r.font.size = Pt(8.5); r.font.color.rgb = rgb(GREY); add_field(fp, "NUMPAGES")

    # ---- cover (full-bleed colour block via a one-cell table) ----
    t = doc.add_table(rows=1, cols=1); t.alignment = WD_TABLE_ALIGNMENT.CENTER
    c = t.rows[0].cells[0]; shade(c, BURG); set_col_widths(t, [TW])
    trPr = t.rows[0]._tr.get_or_add_trPr(); hh = OxmlElement("w:trHeight"); hh.set(qn("w:val"), str(int(25.2 / 2.54 * 1440))); hh.set(qn("w:hRule"), "exact"); trPr.append(hh)
    cell_margins(c, 900, 400, 600, 600)
    p0 = c.paragraphs[0]; add_runs(p0, "PRODUCT REQUIREMENTS", 11, "E9D7A6", True); p0.paragraph_format.space_after = Pt(4)
    p1 = c.add_paragraph(); add_runs(p1, "\u2014\u2014\u2014\u2014\u2014\u2014\u2014", 14, GOLD); p1.paragraph_format.space_after = Pt(18)
    p2 = c.add_paragraph(); r = p2.add_run("LELAM 28\n"); r.font.size = Pt(38); r.font.name = "Georgia"; r.bold = True; r.font.color.rgb = rgb("FFFFFF"); r2 = p2.add_run("(Kerala 28)"); r2.font.size = Pt(26); r2.font.name = "Georgia"; r2.bold = True; r2.font.color.rgb = rgb("FFFFFF"); p2.paragraph_format.space_after = Pt(10)
    p3 = c.add_paragraph(); r = p3.add_run(SUB); r.font.size = Pt(20); r.font.name = "Georgia"; r.font.color.rgb = rgb("E9D7A6"); p3.paragraph_format.space_after = Pt(110)
    for k, v in (("Version", VERSION), ("Date", DATE), ("Product", "Bid Royale 28 (start screen: LELAM), Android"), ("Prepared for", "Management and stakeholders"), ("Status", "Draft for review")):
        pp = c.add_paragraph(); pp.paragraph_format.space_after = Pt(5)
        r = pp.add_run(k + ":  "); r.bold = True; r.font.size = Pt(11); r.font.color.rgb = rgb("E9D7A6")
        r = pp.add_run(v); r.font.size = Pt(11); r.font.color.rgb = rgb("FFFFFF")
    pp = c.add_paragraph(); pp.paragraph_format.space_before = Pt(70)
    r = pp.add_run("Screenshots in this document were captured from the real game running on an Android phone."); r.font.size = Pt(9.5); r.font.color.rgb = rgb("E9D7A6")

    # ---- contents ----
    hp = doc.add_paragraph(); hp.paragraph_format.page_break_before = True
    r = hp.add_run("Contents"); r.font.name = "Georgia"; r.font.size = Pt(21); r.bold = True; r.font.color.rgb = rgb(BURG)
    pPr = hp._p.get_or_add_pPr(); bd = OxmlElement("w:pBdr"); b = OxmlElement("w:bottom"); b.set(qn("w:val"), "single"); b.set(qn("w:sz"), "14"); b.set(qn("w:space"), "3"); b.set(qn("w:color"), GOLD); bd.append(b); pPr.append(bd)
    hp.paragraph_format.space_after = Pt(10)
    # TOC field with cached result
    first = True
    for i, (lvl, text) in enumerate(TOC):
        par = doc.add_paragraph(style="toc %d" % lvl)
        if first:
            r = par.add_run(); fc = OxmlElement("w:fldChar"); fc.set(qn("w:fldCharType"), "begin"); r._r.append(fc)
            r = par.add_run(); it = OxmlElement("w:instrText"); it.set(qn("xml:space"), "preserve"); it.text = ' TOC \\o "1-2" \\h \\z \\u '; r._r.append(it)
            r = par.add_run(); fc = OxmlElement("w:fldChar"); fc.set(qn("w:fldCharType"), "separate"); r._r.append(fc)
            first = False
        par.add_run(text + "\t" + str(pages.get(text, "")))
        if i == len(TOC) - 1:
            r = par.add_run(); fc = OxmlElement("w:fldChar"); fc.set(qn("w:fldCharType"), "end"); r._r.append(fc)

    # ---- body ----
    bm = 100
    def pic_cell(cell, name, cap, w_cm):
        par = cell.paragraphs[0]; par.alignment = WD_ALIGN_PARAGRAPH.CENTER; par.paragraph_format.keep_with_next = True; par.paragraph_format.space_after = Pt(2)
        par.add_run().add_picture(os.path.join(IMG, name + ".jpg"), width=Cm(w_cm))
        cp = cell.add_paragraph(); cp.paragraph_format.space_after = Pt(0)
        add_runs(cp, cap, 8.5, GREY, italic=True)

    for b in NB:
        k = b[0]
        if k in ("h1", "h2", "h3"):
            lvl = int(k[1]); par = doc.add_heading(level=lvl)
            par.add_run(b[1])
            if lvl <= 2:
                bm += 1; bookmark(par, "_Toc%d" % bm, bm)
        elif k == "p":
            par = doc.add_paragraph(); add_runs(par, b[1])
        elif k == "ul":
            for it in b[1]:
                par = doc.add_paragraph(style="List Bullet"); add_runs(par, it)
        elif k == "ol":
            # manual numbering keeps each list restarting at 1
            for i, it in enumerate(b[1], 1):
                par = doc.add_paragraph(); par.paragraph_format.left_indent = Cm(0.9); par.paragraph_format.first_line_indent = Cm(-0.6); par.paragraph_format.space_after = Pt(2)
                add_runs(par, "%d.\u2002%s" % (i, it))
        elif k == "table":
            d = b[1]; ncol = len(d["head"]); ws = d["widths"] or [1 / ncol] * ncol
            wcm = [w * TW for w in ws]; fs = 9 if d["small"] else 9.8
            t = doc.add_table(rows=1, cols=ncol); t.alignment = WD_TABLE_ALIGNMENT.CENTER
            for i, h in enumerate(d["head"]):
                c = t.rows[0].cells[i]; shade(c, BURG); cell_borders(c, BURG); cell_margins(c)
                add_runs(c.paragraphs[0], h, fs, "FFFFFF", True); c.paragraphs[0].paragraph_format.space_after = Pt(0)
            repeat_header(t.rows[0]); no_split(t.rows[0])
            for ri, r_ in enumerate(d["rows"]):
                row = t.add_row(); no_split(row)
                for ci, txt in enumerate(r_):
                    c = row.cells[ci]; cell_borders(c); cell_margins(c)
                    stl = status_style(txt) if d["status_col"] == ci else None
                    if stl: shade(c, stl[0]); add_runs(c.paragraphs[0], txt, fs, stl[1], True)
                    else:
                        if ri % 2 == 1: shade(c, "FAF6F2")
                        add_runs(c.paragraphs[0], txt, fs)
                    c.paragraphs[0].paragraph_format.space_after = Pt(0)
            set_col_widths(t, wcm)
            if len(d["rows"]) <= 9:
                for row in t.rows[:-1]:
                    for c in row.cells:
                        for pp in c.paragraphs: pp.paragraph_format.keep_with_next = True
            sp = doc.add_paragraph(); sp.paragraph_format.space_after = Pt(4); sp.paragraph_format.line_spacing = 0.6
        elif k == "figs":
            d = b[1]; n_ = len(d["items"]); w = d["w"] or (16 / n_ - 0.4 if n_ > 1 else 7)
            t = doc.add_table(rows=1, cols=n_); t.alignment = WD_TABLE_ALIGNMENT.CENTER; no_split(t.rows[0])
            colw = min(TW / n_, w + 0.8)
            for i, (name, cap) in enumerate(d["items"]):
                c = t.rows[0].cells[i]; cell_margins(c, 40, 40, 60, 60); pic_cell(c, name, cap, w)
            set_col_widths(t, [colw] * n_)
            sp = doc.add_paragraph(); sp.paragraph_format.space_after = Pt(2); sp.paragraph_format.line_spacing = 0.5
        elif k == "note":
            d = b[1]; col = {"note": ("FBF4E4", GOLD), "tip": ("E6F3F1", TEAL), "warn": ("FBEAE6", "B34A3A")}[d["kind"]]
            title = d["title"] or {"note": "Note", "tip": "Tip", "warn": "Attention"}[d["kind"]]
            t = doc.add_table(rows=1, cols=1); t.alignment = WD_TABLE_ALIGNMENT.CENTER; no_split(t.rows[0])
            c = t.rows[0].cells[0]; shade(c, col[0]); cell_margins(c, 80, 80, 140, 120)
            tcPr = c._tc.get_or_add_tcPr(); bds = OxmlElement("w:tcBorders"); e = OxmlElement("w:left"); e.set(qn("w:val"), "single"); e.set(qn("w:sz"), "36"); e.set(qn("w:color"), col[1]); bds.append(e); tcPr.append(bds)
            p_ = c.paragraphs[0]; add_runs(p_, title.upper(), 8.5, col[1] if col[1] != GOLD else "8A6A1E", True); p_.paragraph_format.space_after = Pt(1)
            p2_ = c.add_paragraph(); add_runs(p2_, d["text"], 10); p2_.paragraph_format.space_after = Pt(0)
            set_col_widths(t, [TW])
            sp = doc.add_paragraph(); sp.paragraph_format.space_after = Pt(2); sp.paragraph_format.line_spacing = 0.5
    # update fields on open
    settings = doc.settings.element; uf = OxmlElement("w:updateFields"); uf.set(qn("w:val"), "true"); settings.append(uf)
    cp = doc.core_properties; cp.title = TITLE + " \u2013 " + SUB; cp.subject = "Requirements and gameplay documentation"; cp.author = "Game 28 team"
    fix_order(doc.element); fix_order(doc.styles.element); fix_order(doc.settings.element)
    for sct in doc.sections:
        fix_order(sct.footer._element)
    doc.save(path)

if __name__ == "__main__":
    pages = {}
    pj = os.path.join(HERE, "pages.json")
    if os.path.exists(pj): pages = json.load(open(pj, encoding="utf-8"))
    open(os.path.join(HERE, "doc.html"), "w", encoding="utf-8").write(build_html(pages))
    build_docx(os.path.join(OUTDIR, "LELAM28_Requirements_and_Gameplay_v1.0.docx"), pages)
    print("built html + docx; headings:", len(TOC), "blocks:", len(NB))
