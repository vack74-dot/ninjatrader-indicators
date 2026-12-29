# MouseFlex for NinjaTrader 8 Desktop

Description and user guide, version 1.4.4

## Description

**TradingView-style mouse navigation and zoom for NinjaTrader 8 charts.**

Zoom with the wheel, zoom price on the price axis and drag the chart in any direction. No settings, nothing drawn on your chart. Source code included.

## What's new in 1.4.4

**Bug fix: bar width jumped back when zooming.** If you set the bar width yourself (for example to 2 or 3) and then zoomed the chart, the width jumped back to the value from when MouseFlex was loaded (for example 6, 8 or 10).

Zooming now starts from the bar width that is set on the chart. Candles still get wider when you zoom in and narrower when you zoom out, and they return to your own width when you zoom back. The minimum bar width is 1.

## Features

| Action | Result |
|---|---|
| Mouse wheel on chart | Zoom time axis (wider / narrower candles), starting from your own bar width |
| Mouse wheel on price axis | Zoom price (taller / flatter candles). Price panel zooms around the current price, other panels around their middle |
| Shift + mouse wheel | Scroll chart left / right (native NinjaTrader) |
| Drag on chart | Free move: time (native NinjaTrader) + price (MouseFlex) |
| Drag on price axis | Stretch / compress price (native NinjaTrader) |
| Double-click price axis | Auto-scale on for that panel |
| Double-click time axis | Reset bar spacing to the value at load time |
| "F" box on price axis (native) | Back to auto-scale |

## Installation

1. In the Control Center choose **Tools → Import → NinjaScript Add-On** and select `MouseFlex_v1.4.4.zip`.
2. **Restart NinjaTrader** (see troubleshooting: Windows may block the freshly compiled file until restart).
3. On your chart: right-click → **Indicators** (Ctrl+I) → add **MouseFlex** → OK.
4. Right-click the chart → **Data Series** → set **Center price on scale** to off.
5. Optional: save a chart template (right-click → Templates → Save) so new charts get the same settings.

### Updating from 1.4.1

1. Import the new zip and allow it to replace the existing file.
2. Restart NinjaTrader.
3. Check that NinjaScript Output shows `MouseFlex v1.4.4 loaded`.

If you copied `MouseFlex.cs` by hand to a different folder before, delete that old copy first. Two copies cause compile errors.

## Troubleshooting

### Bar width jumps to another value when zooming
This was a bug in 1.4.1 and is fixed in 1.4.4. If it still happens, the old version is still running: see "Not sure which version is running" below.

### Dragging the chart up / down does nothing
**Cause:** "Center price on scale" is on. NinjaTrader re-centres the price after every move and undoes the vertical drag.

**Fix:** right-click the chart → **Data Series** → turn **Center price on scale** off. This is a per-chart setting; save a chart template to keep it for new charts.

Dragging is also skipped while you are moving or drawing a drawing object. This is intended.

### "Unable to load custom assembly … blocked by application control policy" (0x800711C7)
**Cause:** Windows (Smart App Control or an App Control policy) blocks the temporary file NinjaTrader creates when compiling. The new version is not loaded, so you keep running the previous one.

**Fix:** fully close and restart NinjaTrader after importing or compiling. The new version is then loaded normally. On a work or school PC the policy usually comes from your organisation. Ask your IT department.

### Not sure which version is running
Open Control Center → **New → NinjaScript Output**, then remove and re-add MouseFlex on the chart. You should see `MouseFlex v1.4.4 loaded`. No line, or an older version number, means the new build was not loaded (see the item above).

### Mouse wheel does not zoom / "BarDistance not found" in Output
Bar spacing is not part of the official NinjaScript API; MouseFlex reaches it via reflection. A NinjaTrader update may have changed the internal name. Wheel zoom is disabled until MouseFlex is updated. Everything else keeps working.

### Mouse wheel on the price axis does nothing
- Make sure the cursor is on the price axis to the **right** of the chart. A price axis on the left is not supported.
- After adding or removing indicators/panels, remove and re-add MouseFlex so it picks up the new panel scales.

### Candles do not get wider when zooming
On chart styles without a bar width setting (for example some Volumetric or line styles) only the spacing between bars changes.

### Double-click on the time axis resets to the "wrong" zoom
The reset returns to the bar spacing that was active when MouseFlex loaded, not to NinjaTrader's factory default. The bar width follows in proportion to your own setting.

### Scale is stuck after zooming / dragging
Zooming or dragging the price sets the scale to **Fixed**. Click the **F** box on the price axis or double-click the price axis to return to auto-scale.

## Known limitations

- Bar spacing, bar width and fixed / auto scale are reached via reflection. A future NinjaTrader update may disable some features without a compile error; check NinjaScript Output for messages.
- Price axis on the left side is not supported.
- Zoom on the time axis keeps the latest bar anchored on the right (it does not zoom towards the cursor).

## Version history

| Version | Change |
|---|---|
| 1.4.4 | Bug fix: a manually set bar width no longer jumps back when zooming |
| 1.4.1 | First public version |

MouseFlex is not affiliated with TradingView.
