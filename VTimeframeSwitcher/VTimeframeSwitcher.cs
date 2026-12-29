#region Using declarations
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using NinjaTrader.Data;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.NinjaScript;
#endregion

// VTimeframeSwitcher 1.4.1
// One-click timeframe switching for NinjaTrader 8 charts, built for Volumetric bars.
// Adds a row of buttons (or a dropdown) to the chart toolbar. Clicking one changes the chart's timeframe
// without opening the Data Series window, keeps the Volumetric bars type and its settings, and can set the
// "days to load" per timeframe so lower timeframes load fast.
//
// Source and documentation: https://github.com/vack74-dot/ninjatrader-indicators
// License: MIT. Provided as-is, without warranty. Use at your own risk.
//
// Note: NinjaTrader has no public API for changing a chart's data series from an indicator. This indicator calls
// an internal chart method (Chart.OnDataSeriesChanged) through reflection. It can stop working after a NinjaTrader update.
namespace NinjaTrader.NinjaScript.Indicators
{
	public enum VTfPosition
	{
		Toolbar,
		TopLeft,
		TopRight,
		BottomLeft,
		BottomRight
	}

	public enum VTfStyle
	{
		Buttons,
		Dropdown
	}

	public class VTimeframeSwitcher : Indicator
	{
		private class Btn
		{
			public string Label;
			public BarsPeriodType Type;
			public int Value;
			public int Days;
		}

		private const BindingFlags BF = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.FlattenHierarchy;

		private Grid panel;
		private FrameworkElement toolbarContent;
		private Chart chartWindow;
		private List<Btn> btns;
		private bool built;

		protected override void OnStateChange()
		{
			if (State == State.SetDefaults)
			{
				Description = "Timeframe buttons or dropdown in the chart toolbar. Switches timeframe without opening the Data Series window (Volumetric bars).";
				Name = "VTimeframeSwitcher";
				Calculate = Calculate.OnBarClose;
				IsOverlay = true;
				DisplayInDataBox = false;
				PaintPriceMarkers = false;
				IsSuspendedWhileInactive = false;

				ButtonPosition = VTfPosition.Toolbar;
				MenuStyle = VTfStyle.Buttons;
				ButtonFontSize = 12;
				ShowSpinner = true;
				TF1 = "1";   Days1 = 2;
				TF2 = "5";   Days2 = 5;
				TF3 = "15";  Days3 = 10;
				TF4 = "30";  Days4 = 15;
				TF5 = "60";  Days5 = 20;
				TF6 = "180"; Days6 = 30;
				TF7 = "240"; Days7 = 30;
				TF8 = "D";   Days8 = 60;
				TF9 = "";    Days9 = 0;
				TF10 = "";   Days10 = 0;
				DebugOutput = false;
			}
			else if (State == State.Historical)
			{
				if (DebugOutput)
					PrintPeriodInfo();
				if (ChartControl != null)
					ChartControl.Dispatcher.InvokeAsync((Action)(() => { Build(); }));
			}
			else if (State == State.Realtime)
			{
				// all historical data is loaded: the loading spinner is done
				if (ChartControl != null)
					ChartControl.Dispatcher.InvokeAsync((Action)(() => { StopLoading(CurrentChartWindow()); }));
			}
			else if (State == State.Terminated)
			{
				if (ChartControl != null)
					ChartControl.Dispatcher.InvokeAsync((Action)(() => { Dispose2(); }));
			}
		}

		protected override void OnBarUpdate() { }

		#region Period helpers
		private static bool IsVolumetric(BarsPeriod bp)
		{
			return bp != null && bp.BarsPeriodType.ToString() == "Volumetric";
		}

		private static bool IsSupported(BarsPeriod bp)
		{
			if (bp == null)
				return false;
			if (IsVolumetric(bp))
				return true;
			return bp.BarsPeriodType == BarsPeriodType.Minute
				|| bp.BarsPeriodType == BarsPeriodType.Day
				|| bp.BarsPeriodType == BarsPeriodType.Week;
		}

		private bool Matches(Btn b)
		{
			BarsPeriod bp = Bars != null ? Bars.BarsPeriod : null;
			if (bp == null)
				return false;
			if (IsVolumetric(bp))
				return bp.BaseBarsPeriodType == b.Type && bp.BaseBarsPeriodValue == b.Value;
			return bp.BarsPeriodType == b.Type && bp.Value == b.Value;
		}

		private void PrintPeriodInfo()
		{
			try
			{
				BarsPeriod bp = Bars != null ? Bars.BarsPeriod : null;
				if (bp == null)
				{
					Print("VTimeframeSwitcher: no BarsPeriod found");
					return;
				}
				Print("VTimeframeSwitcher: BarsPeriodType=" + bp.BarsPeriodType + " Value=" + bp.Value
					+ " | BaseBarsPeriodType=" + bp.BaseBarsPeriodType + " BaseBarsPeriodValue=" + bp.BaseBarsPeriodValue);
			}
			catch (Exception ex)
			{
				Print("VTimeframeSwitcher: " + ex.Message);
			}
		}

		private List<Btn> ParseButtons()
		{
			List<Btn> list = new List<Btn>();
			string[] tf = new string[] { TF1, TF2, TF3, TF4, TF5, TF6, TF7, TF8, TF9, TF10 };
			int[] days = new int[] { Days1, Days2, Days3, Days4, Days5, Days6, Days7, Days8, Days9, Days10 };

			for (int i = 0; i < tf.Length; i++)
			{
				string t = (tf[i] ?? "").Trim().ToUpperInvariant();
				if (t.Length == 0)
					continue; // empty = slot not used

				Btn b = new Btn { Label = t, Days = days[i] };
				int n;
				if (t == "D" || t == "1D")
				{
					b.Type = BarsPeriodType.Day;
					b.Value = 1;
				}
				else if (t == "W" || t == "1W")
				{
					b.Type = BarsPeriodType.Week;
					b.Value = 1;
				}
				else if (int.TryParse(t, out n) && n > 0)
				{
					b.Type = BarsPeriodType.Minute;
					b.Value = n;
				}
				else
				{
					Print("VTimeframeSwitcher: ignoring unknown timeframe '" + tf[i] + "' (use minutes as a number, D or W)");
					continue;
				}
				list.Add(b);
			}
			return list;
		}
		#endregion

		#region Buttons
		private void Build()
		{
			if (built || ChartControl == null)
				return;

			btns = ParseButtons();
			if (btns.Count == 0)
			{
				Print("VTimeframeSwitcher: no valid timeframes configured.");
				return;
			}

			FrameworkElement content;
			bool inToolbar = false;
			if (ButtonPosition == VTfPosition.Toolbar)
			{
				content = MenuStyle == VTfStyle.Dropdown ? BuildDropdown(true) : BuildButtons(true);
				inToolbar = TryAddToToolbar(content);
			}
			else
			{
				content = MenuStyle == VTfStyle.Dropdown ? BuildDropdown(false) : BuildButtons(false);
			}

			if (!inToolbar)
			{
				VTfPosition pos = ButtonPosition == VTfPosition.Toolbar ? VTfPosition.TopLeft : ButtonPosition;
				if (ButtonPosition == VTfPosition.Toolbar)
					content = MenuStyle == VTfStyle.Dropdown ? BuildDropdown(false) : BuildButtons(false);

				panel = new Grid
				{
					Background = Brushes.Transparent,
					HorizontalAlignment = (pos == VTfPosition.TopRight || pos == VTfPosition.BottomRight) ? HorizontalAlignment.Right : HorizontalAlignment.Left,
					VerticalAlignment = (pos == VTfPosition.BottomLeft || pos == VTfPosition.BottomRight) ? VerticalAlignment.Bottom : VerticalAlignment.Top,
					Margin = new Thickness(4, 2, 4, 2)
				};
				panel.Children.Add(content);
				if (!UserControlCollection.Contains(panel))
					UserControlCollection.Add(panel);
			}
			BringLoaderToEnd();
			built = true;
		}

		private static void PaintBox(Button c, bool active)
		{
			c.Background = new SolidColorBrush(active ? Color.FromRgb(41, 121, 255) : Color.FromRgb(70, 70, 70));
			c.Foreground = new SolidColorBrush(active ? Colors.White : Color.FromRgb(225, 225, 225));
			c.BorderBrush = new SolidColorBrush(active ? Color.FromRgb(120, 170, 255) : Color.FromRgb(125, 125, 125));
			c.FontWeight = active ? FontWeights.Bold : FontWeights.Normal;
		}

		private Button MakeBox(string text, bool active, bool toolbar)
		{
			Button c = new Button
			{
				Content = text,
				FontSize = ButtonFontSize,
				MinWidth = ButtonFontSize * 2.2,
				Padding = new Thickness(5, 1, 5, 1),
				Margin = toolbar ? new Thickness(1, 1, 1, 1) : new Thickness(0, 0, 2, 0),
				VerticalAlignment = VerticalAlignment.Center,
				Focusable = false,
				BorderThickness = new Thickness(1),
				Cursor = Cursors.Hand
			};
			PaintBox(c, active);
			return c;
		}

		private FrameworkElement BuildButtons(bool toolbar)
		{
			StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
			foreach (Btn b in btns)
			{
				Btn bb = b;
				Button c = MakeBox(b.Label, Matches(b), toolbar);
				c.Click += (s, e) => { OnClickBtn(bb); };
				sp.Children.Add(c);
			}
			return sp;
		}

		private FrameworkElement BuildDropdown(bool toolbar)
		{
			string cur = "TF";
			foreach (Btn b in btns)
				if (Matches(b))
					cur = b.Label;

			Button main = MakeBox(cur + " \u25BE", true, toolbar);

			ContextMenu cm = new ContextMenu();
			foreach (Btn b in btns)
			{
				Btn bb = b;
				MenuItem mi = new MenuItem { Header = b.Label, IsChecked = Matches(b) };
				mi.Click += (s, e) => { OnClickBtn(bb); };
				cm.Items.Add(mi);
			}
			main.Click += (s, e) =>
			{
				cm.PlacementTarget = main;
				cm.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
				cm.IsOpen = true;
			};
			return main;
		}

		// The chart window's menu bar (the same place other toolbar add-ons use).
		private bool TryAddToToolbar(FrameworkElement content)
		{
			try
			{
				chartWindow = Window.GetWindow(ChartControl.Parent) as Chart;
				if (chartWindow == null)
				{
					Print("VTimeframeSwitcher: chart window not found, showing the buttons on the chart instead.");
					return false;
				}
				chartWindow.MainMenu.Add(content);
				toolbarContent = content;
				chartWindow.MainTabControl.SelectionChanged += OnTabChanged;
				UpdateVisibility();
				return true;
			}
			catch (Exception ex)
			{
				Print("VTimeframeSwitcher: toolbar failed (" + ex.Message + "), showing the buttons on the chart instead.");
				return false;
			}
		}

		private void Dispose2()
		{
			if (toolbarContent != null && chartWindow != null)
			{
				try
				{
					chartWindow.MainTabControl.SelectionChanged -= OnTabChanged;
					chartWindow.MainMenu.Remove(toolbarContent);
				}
				catch { }
				toolbarContent = null;
				chartWindow = null;
			}
			if (panel != null)
			{
				if (UserControlCollection.Contains(panel))
					UserControlCollection.Remove(panel);
				panel = null;
			}
			btns = null;
			built = false;
		}
		#endregion

		#region Chart tabs
		// All tabs of a chart window share one menu bar. Show these buttons only while this indicator's own tab is selected.
		private object MyTab()
		{
			if (chartWindow == null)
				return null;
			foreach (TabItem tab in chartWindow.MainTabControl.Items)
			{
				ChartTab ct = tab.Content as ChartTab;
				if (ct != null && ct.ChartControl == ChartControl)
					return tab;
			}
			return null;
		}

		private bool TabSelected()
		{
			if (chartWindow == null)
				return true;
			object t = MyTab();
			return t != null && t == chartWindow.MainTabControl.SelectedItem;
		}

		private void OnTabChanged(object sender, SelectionChangedEventArgs e)
		{
			UpdateVisibility();
		}

		private void UpdateVisibility()
		{
			try
			{
				if (chartWindow == null)
					return;
				if (toolbarContent != null)
					toolbarContent.Visibility = TabSelected() ? Visibility.Visible : Visibility.Collapsed;
				Loader l;
				if (loaders.TryGetValue(chartWindow, out l) && l.Root != null)
					l.Root.Visibility = (l.Tab == null || l.Tab == chartWindow.MainTabControl.SelectedItem) ? Visibility.Visible : Visibility.Collapsed;
			}
			catch { }
		}
		#endregion

		#region Loading indicator
		private class Loader
		{
			public FrameworkElement Root;
			public TextBlock Label;
			public System.Windows.Threading.DispatcherTimer Timer;
			public DateTime Start;
			public string Text;
			public RotateTransform Rotate;
			public object Tab; // the chart tab that started the load
		}

		// Static, because NinjaTrader recreates the indicator while the chart reloads. The spinner has to survive that.
		private static readonly Dictionary<Chart, Loader> loaders = new Dictionary<Chart, Loader>();
		private const int MaxSpinnerSeconds = 180;

		private Chart CurrentChartWindow()
		{
			try
			{
				if (chartWindow != null)
					return chartWindow;
				return ChartControl != null ? Window.GetWindow(ChartControl.Parent) as Chart : null;
			}
			catch
			{
				return null;
			}
		}

		private void StartLoading(string label)
		{
			if (!ShowSpinner)
				return;
			try
			{
				Chart w = CurrentChartWindow();
				if (w == null)
					return;
				StopLoading(w);

				Loader l = new Loader { Start = DateTime.Now, Text = "Loading " + label };

				System.Windows.Shapes.Ellipse ring = new System.Windows.Shapes.Ellipse
				{
					Width = 14,
					Height = 14,
					Stroke = new SolidColorBrush(Color.FromRgb(41, 121, 255)),
					StrokeThickness = 2,
					StrokeDashArray = new DoubleCollection(new double[] { 12, 40 }),
					StrokeDashCap = PenLineCap.Round
				};
				l.Rotate = new RotateTransform(0, 7, 7);
				ring.RenderTransform = l.Rotate;
				System.Windows.Media.Animation.DoubleAnimation spin = new System.Windows.Media.Animation.DoubleAnimation(0, 360, new Duration(TimeSpan.FromSeconds(0.9)));
				spin.RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever;
				l.Rotate.BeginAnimation(RotateTransform.AngleProperty, spin);

				l.Label = new TextBlock
				{
					Text = l.Text + " 0s",
					FontSize = Math.Max(9, ButtonFontSize - 1),
					Margin = new Thickness(5, 0, 0, 0),
					VerticalAlignment = VerticalAlignment.Center,
					Foreground = new SolidColorBrush(Color.FromRgb(41, 121, 255))
				};

				StackPanel sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 4, 0) };
				sp.Children.Add(ring);
				sp.Children.Add(l.Label);
				l.Root = sp;

				l.Timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
				l.Timer.Tick += (s2, e2) =>
				{
					int sec = (int)(DateTime.Now - l.Start).TotalSeconds;
					l.Label.Text = l.Text + " " + sec + "s";
					if (sec >= MaxSpinnerSeconds)
						StopLoading(w);
				};
				l.Timer.Start();

				w.MainMenu.Add(l.Root);
				l.Tab = MyTab();
				loaders[w] = l;
			}
			catch (Exception ex)
			{
				Print("VTimeframeSwitcher: spinner failed: " + ex.Message);
			}
		}

		private static void StopLoading(Chart w)
		{
			if (w == null)
				return;
			Loader l;
			if (!loaders.TryGetValue(w, out l))
				return;
			loaders.Remove(w);
			try
			{
				l.Timer.Stop();
				l.Rotate.BeginAnimation(RotateTransform.AngleProperty, null);
				w.MainMenu.Remove(l.Root);
			}
			catch { }
		}

		private void BringLoaderToEnd()
		{
			try
			{
				Chart w = CurrentChartWindow();
				Loader l;
				if (w == null || !loaders.TryGetValue(w, out l))
					return;
				w.MainMenu.Remove(l.Root);
				w.MainMenu.Add(l.Root);
			}
			catch { }
		}
		#endregion

		#region Switching
		private void OnClickBtn(Btn b)
		{
			if (ChartControl == null)
				return;
			if (chartWindow != null && !TabSelected())
				return; // buttons belong to another tab of this chart window

			BarsPeriod bp = Bars != null ? Bars.BarsPeriod : null;
			if (!IsSupported(bp))
			{
				Print("VTimeframeSwitcher: this bars type is not supported (Volumetric and minute/day/week bars only).");
				return;
			}
			if (Matches(b))
				return; // already on this timeframe

			StartLoading(b.Label);
			if (!SwitchTo(b, bp))
				StopLoading(CurrentChartWindow());
		}

		private static object GetProp(object o, string name)
		{
			if (o == null)
				return null;
			Type t = o.GetType();
			PropertyInfo pi = t.GetProperty(name, BF);
			if (pi != null && pi.GetIndexParameters().Length == 0)
				return pi.GetValue(o, null);
			FieldInfo fi = t.GetField(name, BF);
			return fi != null ? fi.GetValue(o) : null;
		}

		private static bool SetProp(object o, string name, object value)
		{
			if (o == null)
				return false;
			Type t = o.GetType();
			PropertyInfo pi = t.GetProperty(name, BF);
			if (pi != null && pi.CanWrite)
			{
				object v = (value != null && pi.PropertyType.IsInstanceOfType(value)) ? value : Convert.ChangeType(value, pi.PropertyType);
				pi.SetValue(o, v, null);
				return true;
			}
			FieldInfo fi = t.GetField(name, BF);
			if (fi != null)
			{
				fi.SetValue(o, value);
				return true;
			}
			return false;
		}

		private static object[] BuildArgs(ParameterInfo[] ps, object[] pool)
		{
			object[] args = new object[ps.Length];
			for (int i = 0; i < ps.Length; i++)
			{
				Type pt = ps[i].ParameterType;
				object val = null;
				foreach (object o in pool)
				{
					if (o != null && pt != typeof(object) && pt.IsInstanceOfType(o))
					{
						val = o;
						break;
					}
				}
				if (val == null && pt.IsValueType)
					val = Activator.CreateInstance(pt);
				args[i] = val;
			}
			return args;
		}

		private void SetDaysToLoad(object props, int days)
		{
			if (props == null || days < 1)
				return;
			try
			{
				PropertyInfo pi = props.GetType().GetProperty("DaysBack", BF);
				if (pi == null || !pi.CanWrite)
				{
					if (DebugOutput)
						Print("VTimeframeSwitcher: 'days to load' is not available in this NinjaTrader version.");
					return;
				}
				object before = pi.GetValue(props, null);
				pi.SetValue(props, Convert.ChangeType(days, pi.PropertyType), null);
				if (DebugOutput)
					Print("VTimeframeSwitcher: days to load " + before + " -> " + pi.GetValue(props, null));
			}
			catch (Exception ex)
			{
				Exception ie = ex.InnerException ?? ex;
				Print("VTimeframeSwitcher: could not set days to load: " + ie.Message);
			}
		}

		private bool SwitchTo(Btn b, BarsPeriod current)
		{
			try
			{
				object cb = GetProp(this, "ChartBars");
				object props = GetProp(cb, "Properties");
				object owner = GetProp(ChartControl, "OwnerChart");
				object oldBp = GetProp(props, "BarsPeriod");
				if (oldBp == null)
					oldBp = current;

				if (owner == null || oldBp == null)
				{
					Print("VTimeframeSwitcher: chart objects not found, cannot switch.");
					return false;
				}

				// copy of the current period with only the timeframe changed; the bars type (e.g. Volumetric) is kept
				object nb = oldBp;
				MethodInfo clone = oldBp.GetType().GetMethod("Clone", BF, null, Type.EmptyTypes, null);
				if (clone != null)
					nb = clone.Invoke(oldBp, null);

				if (IsVolumetric(current))
				{
					SetProp(nb, "BaseBarsPeriodType", b.Type);
					SetProp(nb, "BaseBarsPeriodValue", b.Value);
				}
				else
				{
					SetProp(nb, "BarsPeriodType", b.Type);
					SetProp(nb, "Value", b.Value);
				}

				SetDaysToLoad(props, b.Days);

				MethodInfo m = null;
				foreach (MethodInfo mi in owner.GetType().GetMethods(BF))
				{
					if (mi.Name == "OnDataSeriesChanged")
					{
						m = mi;
						break;
					}
				}
				if (m == null)
				{
					Print("VTimeframeSwitcher: this NinjaTrader version does not offer the chart method needed to switch. Please report your NinjaTrader version.");
					return false;
				}

				object[] pool = new object[] { nb, ChartControl, Instrument, new CancelEventArgs() };
				m.Invoke(owner, BuildArgs(m.GetParameters(), pool));
				if (DebugOutput)
					Print("VTimeframeSwitcher: switched to " + b.Label);
				return true;
			}
			catch (Exception ex)
			{
				Exception ie = ex.InnerException ?? ex;
				Print("VTimeframeSwitcher: switching failed: " + ie.Message);
				return false;
			}
		}
		#endregion

		#region Properties
		private const string G1 = "00. Display";
		private const string G9 = "99. Advanced";

		[Display(Name = "Position", Description = "Toolbar = in the chart window top menu bar. The other positions draw on the chart itself.", GroupName = G1, Order = 0)]
		public VTfPosition ButtonPosition { get; set; }

		[Display(Name = "Style", Description = "A row of buttons, or one button with a dropdown list.", GroupName = G1, Order = 1)]
		public VTfStyle MenuStyle { get; set; }

		[Range(7, 24)]
		[Display(Name = "Font size", GroupName = G1, Order = 2)]
		public int ButtonFontSize { get; set; }

		[Display(Name = "Show loading spinner", Description = "Show a spinning circle with the elapsed seconds in the toolbar while the chart loads after a timeframe switch.", GroupName = G1, Order = 3)]
		public bool ShowSpinner { get; set; }

		[Display(Name = "Timeframe", Description = "Minutes as a number (5 = 5 minute), D = daily, W = weekly. Empty = no button.", GroupName = "01. Button 1", Order = 0)]
		public string TF1 { get; set; }

		[Range(0, 3650)]
		[Display(Name = "Days to load", Description = "Days of history to load for this timeframe. 0 = keep the chart own setting. WARNING: more days = much longer load time (Volumetric bars are built from tick data).", GroupName = "01. Button 1", Order = 1)]
		public int Days1 { get; set; }

		[Display(Name = "Timeframe", Description = "Minutes as a number (5 = 5 minute), D = daily, W = weekly. Empty = no button.", GroupName = "02. Button 2", Order = 0)]
		public string TF2 { get; set; }

		[Range(0, 3650)]
		[Display(Name = "Days to load", Description = "Days of history to load for this timeframe. 0 = keep the chart own setting. WARNING: more days = much longer load time (Volumetric bars are built from tick data).", GroupName = "02. Button 2", Order = 1)]
		public int Days2 { get; set; }

		[Display(Name = "Timeframe", Description = "Minutes as a number (5 = 5 minute), D = daily, W = weekly. Empty = no button.", GroupName = "03. Button 3", Order = 0)]
		public string TF3 { get; set; }

		[Range(0, 3650)]
		[Display(Name = "Days to load", Description = "Days of history to load for this timeframe. 0 = keep the chart own setting. WARNING: more days = much longer load time (Volumetric bars are built from tick data).", GroupName = "03. Button 3", Order = 1)]
		public int Days3 { get; set; }

		[Display(Name = "Timeframe", Description = "Minutes as a number (5 = 5 minute), D = daily, W = weekly. Empty = no button.", GroupName = "04. Button 4", Order = 0)]
		public string TF4 { get; set; }

		[Range(0, 3650)]
		[Display(Name = "Days to load", Description = "Days of history to load for this timeframe. 0 = keep the chart own setting. WARNING: more days = much longer load time (Volumetric bars are built from tick data).", GroupName = "04. Button 4", Order = 1)]
		public int Days4 { get; set; }

		[Display(Name = "Timeframe", Description = "Minutes as a number (5 = 5 minute), D = daily, W = weekly. Empty = no button.", GroupName = "05. Button 5", Order = 0)]
		public string TF5 { get; set; }

		[Range(0, 3650)]
		[Display(Name = "Days to load", Description = "Days of history to load for this timeframe. 0 = keep the chart own setting. WARNING: more days = much longer load time (Volumetric bars are built from tick data).", GroupName = "05. Button 5", Order = 1)]
		public int Days5 { get; set; }

		[Display(Name = "Timeframe", Description = "Minutes as a number (5 = 5 minute), D = daily, W = weekly. Empty = no button.", GroupName = "06. Button 6", Order = 0)]
		public string TF6 { get; set; }

		[Range(0, 3650)]
		[Display(Name = "Days to load", Description = "Days of history to load for this timeframe. 0 = keep the chart own setting. WARNING: more days = much longer load time (Volumetric bars are built from tick data).", GroupName = "06. Button 6", Order = 1)]
		public int Days6 { get; set; }

		[Display(Name = "Timeframe", Description = "Minutes as a number (5 = 5 minute), D = daily, W = weekly. Empty = no button.", GroupName = "07. Button 7", Order = 0)]
		public string TF7 { get; set; }

		[Range(0, 3650)]
		[Display(Name = "Days to load", Description = "Days of history to load for this timeframe. 0 = keep the chart own setting. WARNING: more days = much longer load time (Volumetric bars are built from tick data).", GroupName = "07. Button 7", Order = 1)]
		public int Days7 { get; set; }

		[Display(Name = "Timeframe", Description = "Minutes as a number (5 = 5 minute), D = daily, W = weekly. Empty = no button.", GroupName = "08. Button 8", Order = 0)]
		public string TF8 { get; set; }

		[Range(0, 3650)]
		[Display(Name = "Days to load", Description = "Days of history to load for this timeframe. 0 = keep the chart own setting. WARNING: more days = much longer load time (Volumetric bars are built from tick data).", GroupName = "08. Button 8", Order = 1)]
		public int Days8 { get; set; }

		[Display(Name = "Timeframe", Description = "Minutes as a number (5 = 5 minute), D = daily, W = weekly. Empty = no button.", GroupName = "09. Button 9", Order = 0)]
		public string TF9 { get; set; }

		[Range(0, 3650)]
		[Display(Name = "Days to load", Description = "Days of history to load for this timeframe. 0 = keep the chart own setting. WARNING: more days = much longer load time (Volumetric bars are built from tick data).", GroupName = "09. Button 9", Order = 1)]
		public int Days9 { get; set; }

		[Display(Name = "Timeframe", Description = "Minutes as a number (5 = 5 minute), D = daily, W = weekly. Empty = no button.", GroupName = "10. Button 10", Order = 0)]
		public string TF10 { get; set; }

		[Range(0, 3650)]
		[Display(Name = "Days to load", Description = "Days of history to load for this timeframe. 0 = keep the chart own setting. WARNING: more days = much longer load time (Volumetric bars are built from tick data).", GroupName = "10. Button 10", Order = 1)]
		public int Days10 { get; set; }

		[Display(Name = "Debug output", Description = "Print what the indicator does to the NinjaScript Output window.", GroupName = G9, Order = 0)]
		public bool DebugOutput { get; set; }
		#endregion
	}
}
