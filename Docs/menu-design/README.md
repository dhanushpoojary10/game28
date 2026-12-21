# Start screen: the Velvet Curtain design

The start screen (Assets/_Game28/Scripts/Game/HomeView.cs) is built from this design, in the colours and type of whichever table theme is chosen.

- `A-Velvet-Menu.dc.html`: the live design screen (390 x 844), with every animation. Source of all numbers in HomeView (positions, keyframes, easing).
- `A-Velvet-Spec.dc.html`: the spec board (layout, entrance timeline, idle loops, button states).
- `artifact_velvet_idle.png`: the design rendered at 1080 px wide, a few seconds in (idle state), to compare the Unity capture against.
- `build_static_page.py`: turns the design screen into a plain HTML page (for measuring element boxes or taking a reference screenshot).

Theme colours live in `MenuStyle.cs`; the Velvet Room values are the design's own, the other three are the same design recoloured.
Editor test aids (Game28 menu): Menu Test On/Off (open on the start screen even when Parity is on), Menu Theme/..., Menu Speed/Slow (entrance at 0.2x), Menu Test Tap Play.
