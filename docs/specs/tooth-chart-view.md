# The tooth chart seen from another side (VIEW-DRAG)

> **Status (2026-12-31): approved** (owner: "What you said above sound good. Build it",
> [owner-questions.md](../decisions/owner-questions.md#the-tooth-chart-seen-from-another-side-2026-12-31)). All three steps of section 6 are built.
> For staff: [See the teeth from another side](../how-to/turn-the-tooth-chart.md).

Staff asked whether the chart's viewing angle can be changed by dragging. There was none: the teeth were always seen straight from the front, with their chewing surfaces in a second row. What the Movements tab has,
**Rotate/Tip**, turns the tooth itself and is saved with the patient. This adds a view: how the chart is looked at, for the moment.

## 1. What it is

| With | The chart |
|---|---|
| The right mouse button, dragged up or down | tilts all teeth of the front rows, up to 75 degrees: the chewing surfaces come to the front, in both arches |
| The right mouse button, dragged left or right | turns every tooth around its own length, up to 70 degrees to each side |
| The wheel | makes the chart larger at the pointer, up to four times, and smaller again down to its usual size |
| The wheel held and dragged | moves the zoomed chart, as far as its edge |
| **Tongue Side** in the chart's menu, and over the chart where there is room (1.1) | shows the front rows from the tongue; while it does, the button **Front Side** brings them back. What was tilted and turned stays so |
| A click of the right button | opens the chart's menu (Show Big, Save to Images, Tongue Side, Normal View) |
| **Normal View** over the chart, shown only while the view is changed; or a double-click where no tooth is | is as always |
| The left button | chooses teeth, as always |

- **The arch under the hand follows the hand.** An upper tooth pushed up, and a lower tooth pulled down, show their chewing surface; the other arch does the same, mirrored.
- **Small movements snap back:** an angle under 4 degrees is none when the button is let go, each direction by itself, so that a drag straight up tilts without turning.
- **The foot of the chart says so** while the view is changed: "Seen from another angle", "Seen from the tongue side" or "Zoomed in".
- **Keyboard and touch:** nothing in the chart needs the keyboard, as before; on a touch screen, a finger held and then dragged is Windows' right button, and two fingers spread are its wheel.

### 1.1 Where the buttons and the words stand

**Nothing stands over the chart in the normal view,** unless there is room that nothing ever takes. At the chart's usual proportions, at every size, there is none: crowns, roots, implants, an X, a watch, a third molar or a permanent
tooth that is not through yet can be at each edge. So **Tongue Side** is in the menu there: a click of the right button, or the toolbar's **Tooth Chart**. A chart that is wider, as the Big Tooth Chart on
most screens, has room at its sides, and a taller one above the front teeth: the button stands there.

**While the view is changed** both buttons are there at every size: in the upper corners, no higher than the back teeth's roots leave free; at the foot, if a watch or a tooth's text is at the head. The words take the first place where no
button, watch or number is, at the foot before the head. With watches at the head and at the foot the buttons cover some until the view is normal again.

## 2. What it is not

- **Nothing is saved,** in no database and no file. The next patient, leaving the module, and choosing a drawing tool bring the normal view back. The Big Tooth Chart window has a view of its own.
- **Only the screen.** Prints, letters, treatment plans, sheets, the dashboard and **Save to Images** always show the normal view: they build their picture without one (section 4).
- **No free turning in every direction:** every position can be read at a glance, and no tooth ends upside down.
- **Not in the simple 2D chart,** which has drawings of teeth and no models. Charts that only show something (File > Graphics, the perio chart, sheets) do not turn.

## 3. What is on the teeth

| On the chart | While the view is changed |
|---|---|
| Fillings, crowns, implants, brackets, a space maintainer's bar, teeth not yet through, missing teeth | go with the teeth |
| Root canals, build-ups, wires, elastics | go with the teeth; lines keep their width |
| The X of an extraction | goes along with the tilt and stays as wide as it is: turned, it would be seen from its edge |
| The row of chewing surfaces | turns with the others and does not tilt: it is tilted already, and would run into the numbers. **Tongue Side** leaves it as it is |
| Numbers, the chosen teeth's boxes, a sealant's "S", watches, the texts at the edge, the line between the arches | stay where they are; zoomed, they grow with the teeth |
| Drawings and texts made by hand | grow and move with a zoomed chart. While it is tilted, turned or seen from the tongue side they are hidden, and the foot of the chart says "Drawings and text hidden": they were drawn over the normal view |
| What was dictated and waits | as before, at half strength |

**The tongue side is shown mirrored,** as in the lingual rows of the graphical perio chart: each tooth keeps its place over its number, and its mesial side is still the one toward the middle.

**L5 from the tongue side is half as high** as in the normal view. There it reaches up to where the crown no longer hides it ([lingual-class-v.md, section 5](lingual-class-v.md#5-seen-on-upper-teeth-too-l5-seen-2026-12-31)); from
the tongue nothing hides it, and at that height it would cover most of an upper tooth and look larger than L.

A click chooses **the tooth that is seen** under the mouse. Where none is, it chooses the nearest place, as always.

## 4. How it is built

- `ToothChartView`: the angles, limits, snap and dragging, and the rotation of a tooth. Arithmetic without a window.
- `ToothSceneBuilder.Build(data, view)`: the scene with the rotation between the movements the tooth has in the patient's chart and its place in the row. `Build(data)`, which every picture that leaves the screen uses,
  has no view; a test compares both for every scene of the chart's tests.
- **Zoomed,** the scene is that of a larger chart, of which the part that is seen is cut out (`ToothScene.GetPart`), so numbers and lines are sharp at every size. The renderer and the chart's data know nothing of it:
  a click is told to them as the point it would be on the usual size.
- `ToothQuickRenderer`: **the picture while the hand moves.** The chart's own smoothed picture takes a third to half a second, the quick live view a tenth. This one draws the same models, light and colours by plain
  arithmetic on all processors, without WPF. When the hand rests, the chart's own picture takes its place. It also knows which tooth each point shows.
- The live view (the per-computer choice of a faster, rougher chart) gives way to the picture while the view is changed, and comes back with the normal view.
- `ToothGraphic.CreateModel("tongue 3")`: a tooth's model with the lower L5 band, for the front row from the tongue side only.
- `ToothChartViewBar`: the buttons, the menu items and the words, for the Chart module and the Big window.

**Measured** with 32 teeth on a build computer that was busy with tests: 11 to 41 milliseconds a picture at the usual size (410 x 307), 30 to 45 at twice that, so 22 to 90 pictures a second. Held to two of its 16
processors: 22 to 35 at the usual size, 105 to 180 at twice that, and 33 there at half the fineness. A drag whose picture took more than 45 milliseconds goes on at half the fineness.

## 5. Where it meets what exists

- **The right button chose teeth** like the left one, on the chart of the Chart module and the big one. It no longer does there. The chart had no menu of its own; the one of the toolbar's **Tooth Chart** button now opens over it too.
- **The Tooth Chart button's menu** on the toolbar has Tongue Side and Normal View too.
- **Movements** says under its boxes that they move the tooth itself, and how to turn only the view.
- **The grip** for the chart's size in the lower right corner keeps its drag and its double-click ([FB-3b](fb3-revisions.md#3-fb-3b-the-tooth-chart-resizable)).
- **The drawing tools:** choosing one brings the normal view back, and Tongue Side asks for the pointer first.

## 6. Steps

1. Tilting and turning, the normal view, the words, the Big window.
2. The tongue side by one button.
3. Zooming with the wheel, moving the zoomed chart.
