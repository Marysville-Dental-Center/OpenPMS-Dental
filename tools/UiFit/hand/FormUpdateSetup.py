"""FormUpdateSetup on the grid (UI-12 slice 11, layout script on the planner's tree). The planner kept main's 20 px boxes at a 24 px
pitch, the Web Proxy group at x 69 (on no column), the Recopy note at 12 and its button 39 px under it, and the wide boxes ending 50 px short
of the right padding. Every row at the field height and the row pitch on the label and field columns; the Recopy note right-aligned in the
label column with Recopy on its first line at the field column.

UPDATE-CHECK added the check interval's row under the Recopy note. UPDATE-SETUP (owner, 2026-12-13, "Consolidate"; docs/specs/update-setup.md)
removed Open Dental's update-server, web proxy, msi and other-databases rows (nothing read them): the rows that stay start at the top padding,
the note is as tall as its two lines, and the bottom bar is the section gap under the last row."""
import importlib.util
import os

_spec = importlib.util.spec_from_file_location("_s11", os.path.join(os.path.dirname(os.path.abspath(__file__)), "_s11.py"))
s = importlib.util.module_from_spec(_spec)
_spec.loader.exec_module(s)

def layout(h):
    x = h.n("textUpdateTime").nx
    y = s.PAD
    h.set("textUpdateTime", x, y, None, h.H)
    s.label_before(h, "label12", "textUpdateTime")
    t = h.n("textUpdateTime")
    h.set("butChangeTime", x + t.nw + 6, y, None, h.H)
    y += h.H + 4
    rw = x - 6 - s.PAD
    h.text_align("labelRecopy", "TopRight")
    h.set("labelRecopy", s.PAD, y + 3, rw, h.note_h("labelRecopy", rw))
    h.set("butRecopy", x, y, None, 24)
    y = h.n("labelRecopy").ny + h.n("labelRecopy").nh + 6
    m = h.n("textUpdateCheckMinutes")
    h.set("textUpdateCheckMinutes", x, y)
    h.set("labelUpdateCheck", s.PAD, y, rw, m.nh)
    h.set("labelUpdateCheckMinutes", x + m.nw + 6, y, s.W(h) - s.PAD - (x + m.nw + 6), m.nh)
    y += m.nh + s.SECTION
    s.size(h, None, y + 24 + s.PAD)
    s.bar(h, right=("butSave",), bh=24)
