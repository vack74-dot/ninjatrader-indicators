# VTimeframeSwitcher for NinjaTrader 8

One-click timeframe switching for NinjaTrader 8 charts, built for **Volumetric bars**.

Add a row of timeframe buttons (or a dropdown) to the chart toolbar. Click a button and the chart switches timeframe, with no trip through the Data Series window. The Volumetric bars type and its settings stay as they are, and you can set how many days of history load for each timeframe, so lower timeframes load fast.

Each timeframe is a grey box with a border. The current timeframe is highlighted in blue. While the chart loads after a switch, a spinning circle with a load timer (elapsed seconds) appears next to the buttons and disappears when loading is done.

> **Note:** keep in mind that loading more days means a longer load time. Volumetric bars are built from tick data, so every switch reloads the ticks for the days you set under **Days to load**. Use fewer days on small timeframes and more on larger ones.

## Features

- Timeframe buttons or a single dropdown, in the chart toolbar or on the chart itself.
- Keeps the Volumetric bars type and its settings (such as ticks per level) when switching.
- Highlights the active timeframe.
- Shows a spinning circle with the elapsed seconds in the toolbar while the chart loads.
- Optionally add your own custom timeframes (minutes, daily, weekly), up to 10 buttons. Two button slots are empty by default for this.
- Days to load per timeframe: 2 days on 1-minute, 30 days on 240-minute, and so on. This is the biggest factor in how long a switch takes.
- Works on futures, index, crypto and perpetual futures (perps) instruments (tested on ES, NQ, YM, DAX, crypto and perps). It does not work on stocks or forex.
- Picks up the instrument and current bars type from the chart. Nothing to enter by hand.

## Requirements

- NinjaTrader 8 Desktop.
- For Volumetric bars: the Order Flow+ license, and Tick Replay enabled on your data connection for historical data.
- Works on a chart whose main series is Volumetric. Plain minute, day and week charts are also handled, but this has been tested far less (see Limitations).

## Installation

1. Download `VTimeframeSwitcher.cs`.
2. Copy it to `Documents\NinjaTrader 8\bin\Custom\Indicators`.
3. In NinjaTrader open **New > NinjaScript Editor** and press **F5** to compile. If it reports an error, please report it together with your NinjaTrader version.
4. Open a Volumetric chart, right-click, choose **Indicators**, add **VTimeframeSwitcher** and press OK.

The buttons appear in the top menu bar of the chart window.

## Updating

Replace the file, press F5, then **remove the indicator from the chart and add it again**. A chart keeps the settings the indicator had when it was added, so an updated indicator shows old settings or missing options until you re-add it.

## Settings

| Group | Setting | What it does | Default |
|---|---|---|---|
| 00. Display | Position | **Toolbar** puts the buttons in the chart window's top menu bar. TopLeft, TopRight, BottomLeft and BottomRight draw them on the chart. If the toolbar is not available the buttons are drawn top left on the chart. | Toolbar |
| 00. Display | Style | **Buttons** (a row) or **Dropdown** (one button with a list). | Buttons |
| 00. Display | Font size | Text size of the buttons. | 12 |
| 00. Display | Show loading spinner | Shows a spinning circle with the elapsed seconds in the toolbar while the chart loads after a switch. It disappears when the chart has finished loading. | On |
| 01. Button 1 ... 10. Button 10 | Timeframe | Minutes as a number, `D` for daily, `W` for weekly. Leave empty to hide the button. | 1, 5, 15, 30, 60, 180, 240, D (Buttons 9 and 10 are empty) |
| 01. Button 1 ... 10. Button 10 | Days to load | Days of history to load for this timeframe. 0 keeps the chart's own setting. | 2, 5, 10, 15, 20, 30, 30, 60 (Buttons 9 and 10: 0) |
| 99. Advanced | Debug output | Prints what the indicator does to the NinjaScript Output window. | Off |

Each button has its own group with two fields, so you set the timeframe and its days side by side.

Example: to get 3, 5, 15 minute and daily buttons, set Button 1 to `3`, Button 2 to `5`, Button 3 to `15`, Button 4 to `D`, and empty the Timeframe of Buttons 5 to 10. Buttons 9 and 10 are free slots for extra timeframes.

## Usage tips

- **Longer load times (see the note at the top).** Volumetric bars are built from tick data, so a switch reloads that data. How many days you load decides the wait. Keep the days low on small timeframes and raise them on larger ones. If a larger timeframe shows only a few bars, raise its Days to load.
- **Several windows.** Each chart window gets its own copy of the indicator, so add it to every chart you want it on.
- **Indicators on the chart.** Other indicators recalculate after each switch, as they do when you change the data series by hand.

## How it works

NinjaTrader 8 has no public API for changing a chart's data series from an indicator. This indicator:

1. Reads the chart's current bars period.
2. Makes a copy with only the base timeframe changed. For Volumetric bars that is the base period; for plain bars it is the period itself.
3. Optionally sets the chart's days to load.
4. Calls the chart window's internal `OnDataSeriesChanged` method through reflection, the same method the Data Series window uses when you press OK.

The buttons use the same menu-bar hook that other chart toolbar add-ons use.

## Limitations

- **Uses an internal NinjaTrader method.** A NinjaTrader update can rename or change it and break the switching. If that happens the indicator prints a message in the Output window. Please open an issue with your NinjaTrader version.
- **Tested with:** ES, NQ, YM and DAX (futures and index instruments), crypto and perps, Volumetric bars, NinjaTrader 8 Desktop. It does not work on forex and stocks. Plain minute, day and week bars are implemented but not tested as much.
- **Not supported:** tick, volume, range, renko and other non-time bars. The indicator prints a message and does nothing on those charts.
- **Base timeframes for Volumetric bars** must be ones NinjaTrader allows for Volumetric bars. Daily works. Weekly may not on a Volumetric chart.
- **One main series per chart.** The indicator switches the chart's main data series. On charts with several data series, check the result.
- **Not a trading tool.** This is a convenience for charting. Nothing here is financial advice.

## Troubleshooting

| Problem | Likely cause and fix |
|---|---|
| Buttons are on the chart, not in the toolbar | The indicator's **Position** is not set to Toolbar. Open its settings and change it. |
| Nothing happens when I click | Turn on **Debug output** and click again. Read the line in the Output window. If it says the chart method was not found, your NinjaTrader version is not supported yet. |
| It prints "bars type is not supported" | The chart is not Volumetric, minute, day or week bars. |
| A switch takes about 10 seconds | The chart is loading too many days of tick data. Lower the value in **Days to load** for that timeframe. |
| A larger timeframe shows very few bars | **Days to load** is too low for that timeframe. Raise it. |
| Old settings after an update | Remove the indicator from the chart and add it again. |
| Compile error after pressing F5 | Please report it with the error text and your NinjaTrader version. |

## Uninstall

Remove the indicator from your charts, close NinjaTrader's charts using it, delete `VTimeframeSwitcher.cs` from the `Indicators` folder and press F5 in the NinjaScript Editor.

## Changelog

- **1.4.1** Buttons and the loading spinner only show on the chart tab that has the indicator; clicks from another tab are ignored.
- **1.4.0** Loading spinner with elapsed seconds in the toolbar while the chart loads.
- **1.3.2** Note about load times added to the README and to the Days to load tooltip.
- **1.3.1** Two extra empty button slots (10 in total).
- **1.3.0** Settings reorganised: one group per button (timeframe and days to load side by side), replacing the comma separated lists.
- **1.2.1** Default font size 12, grey bordered boxes for all buttons.
- **1.2.0** Community release. English interface, one group per button with its own days to load, buttons in the chart's menu bar, dropdown style, removed internal test settings.
