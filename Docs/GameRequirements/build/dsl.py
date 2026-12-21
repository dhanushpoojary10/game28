"""A tiny block language for the document. content1.py and content2.py fill BLOCKS; render.py turns them into .docx and .html."""
BLOCKS = []

def h1(t): BLOCKS.append(("h1", t))
def h2(t): BLOCKS.append(("h2", t))
def h3(t): BLOCKS.append(("h3", t))
def p(t): BLOCKS.append(("p", t))
def ul(*items): BLOCKS.append(("ul", list(items)))
def ol(*items): BLOCKS.append(("ol", list(items)))
def table(head, rows, widths=None, status_col=None, small=False): BLOCKS.append(("table", dict(head=head, rows=rows, widths=widths, status_col=status_col, small=small)))
def figs(*items, w=None): BLOCKS.append(("figs", dict(items=list(items), w=w)))   # items: (image name, caption)
def note(t, kind="note", title=None): BLOCKS.append(("note", dict(text=t, kind=kind, title=title)))
def pagebreak(): BLOCKS.append(("pagebreak",))
