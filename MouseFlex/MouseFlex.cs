#region Using declarations
using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Input;
using NinjaTrader.Gui;
using NinjaTrader.Gui.Chart;
using NinjaTrader.NinjaScript;
using WPoint      = System.Windows.Point;
using NTPanel     = NinjaTrader.Gui.Chart.ChartPanel;
#endregion

// =====================================================================================
//  MouseFlex v1.4.4  –  TradingView-style mouse navigation and zoom
//                     for NinjaTrader 8 Desktop
//
//  Wheel ....................... zoom time axis (wider/narrower candles), starting from
//                                the bar width that is set on the chart right now
//  Wheel on price axis ......... zoom price (price panel: around current price,
//                                other panels: around the middle)
//  Shift + wheel ............... scroll chart left/right (native NinjaTrader)
//  Drag on chart ............... free move: time (native NinjaTrader) + price (MouseFlex)
//  Drag on price axis .......... stretch / compress (native NinjaTrader)
//  Double-click price axis ..... auto-scale on (that panel)
//  Double-click time axis ...... reset bar spacing to default
//  "F" box (native) ............ back to auto-scale
//
//  Version history
//  v1.4.4  Bug fix: a manually set bar width (for example 2 or 3) jumped back to the
//          width from when the indicator was loaded as soon as you zoomed the chart.
//          Zooming now starts from the bar width that is set on the chart.
//  v1.4.1  First public version.
//
//  Note: bar spacing and fixed/auto scale are not part of the supported NinjaScript
//  API. MouseFlex reaches them via reflection, so it always compiles, but a future
//  NinjaTrader update may disable some features. Check the Output window for messages.
// =====================================================================================

namespace NinjaTrader.NinjaScript.Indicators
{
	public class MouseFlex : Indicator
	{
		// ---------- fixed TradingView-like values ----------
		private const double ZoomPerNotch   = 1.12;   // factor per wheel notch
		private const double MinBarDistance = 1.0;
		private const double MaxBarDistance = 250.0;
		private const double DragStartPx    = 3.0;    // pixels before vertical dragging starts

		private enum Zone { None, Plot, PriceAxis, TimeAxis }

		private ChartControl cc;
		private bool         hooked;
		private ChartScale   ownScale;
		private readonly Dictionary<NTPanel, List<ChartScale>> scaleCache = new Dictionary<NTPanel, List<ChartScale>>();

		private double defaultBarDistance = -1;
		private double widthRatio         = -1;       // bar width / bar spacing, taken from the user's own setting
		private double lastBarDistance    = -1;       // spacing and width as MouseFlex left them after the last zoom
		private double lastBarWidth       = -1;
		private bool   warnedBarDistance;

		// vertical dragging
		private bool       dragCandidate, dragging, dragBlocked;
		private double     dragStartY, dragMax, dragMin;
		private ChartScale dragScale;
		private NTPanel    dragPanel;

		#region Lifecycle
		protected override void OnStateChange()
		{
			if (State == State.SetDefaults)
			{
				Description              = "TradingView-style mouse navigation and zoom";
				Name                     = "MouseFlex";
				Calculate                = Calculate.OnBarClose;
				IsOverlay                = true;
				DisplayInDataBox         = false;
				DrawOnPricePanel         = false;
				PaintPriceMarkers        = false;
				IsAutoScale              = false;
				IsSuspendedWhileInactive = false;
				ScaleJustification       = ScaleJustification.Right;
			}
			else if (State == State.Historical)
			{
				if (ChartControl != null && !hooked)
					ChartControl.Dispatcher.InvokeAsync(new Action(Hook));
			}
			else if (State == State.Terminated)
			{
				if (cc != null)
					cc.Dispatcher.InvokeAsync(new Action(Unhook));
			}
		}

		protected override void OnBarUpdate() { }

		private void Hook()
		{
			if (hooked || ChartControl == null) return;
			cc = ChartControl;

			cc.PreviewMouseWheel          += OnWheel;
			cc.PreviewMouseLeftButtonDown += OnLeftDown;
			cc.PreviewMouseMove           += OnMove;
			cc.PreviewMouseLeftButtonUp   += OnLeftUp;

			defaultBarDistance = GetBarDistance();
			hooked = true;

			Print("MouseFlex v1.4.4 loaded");
		}

		private void Unhook()
		{
			if (!hooked || cc == null) return;

			cc.PreviewMouseWheel          -= OnWheel;
			cc.PreviewMouseLeftButtonDown -= OnLeftDown;
			cc.PreviewMouseMove           -= OnMove;
			cc.PreviewMouseLeftButtonUp   -= OnLeftUp;
			hooked = false;
		}
		#endregion

		#region Mouse
		private void OnWheel(object sender, MouseWheelEventArgs e)
		{
			// Wheel on the price axis: zoom price (taller/flatter candles)
			NTPanel axisPanel;
			if (ZoneAt(ToPx(e.GetPosition(cc)), out axisPanel) == Zone.PriceAxis && axisPanel != null)
			{
				ZoomPrice(axisPanel, e.Delta);
				e.Handled = true;
				return;
			}

			// Shift + wheel: let NinjaTrader scroll left/right natively
			if ((Keyboard.Modifiers & ModifierKeys.Shift) != 0) return;

			double cur = GetBarDistance();
			if (cur <= 0) return;

			SetZoom(cur * Math.Pow(ZoomPerNotch, e.Delta / 120.0));
			e.Handled = true;
		}

		private void OnLeftDown(object sender, MouseButtonEventArgs e)
		{
			WPoint px = ToPx(e.GetPosition(cc));
			NTPanel p;
			Zone z = ZoneAt(px, out p);

			if (e.ClickCount == 2)
			{
				if (z == Zone.PriceAxis && p != null)
				{
					foreach (ChartScale s in ScalesOf(p)) SetScaleAuto(s);
					cc.InvalidateVisual();
					e.Handled = true;
					return;
				}
				if (z == Zone.TimeAxis)
				{
					ResetZoom();
					e.Handled = true;
					return;
				}
			}

			dragCandidate = false;
			if (z == Zone.Plot && p != null && Keyboard.Modifiers == ModifierKeys.None)
			{
				ChartScale s = ScaleFor(p);
				if (s != null && s.MaxValue > s.MinValue)
				{
					dragCandidate = true;
					dragging      = false;
					dragBlocked   = false;
					dragStartY    = px.Y;
					dragPanel     = p;
					dragScale     = s;
					dragMax       = s.MaxValue;
					dragMin       = s.MinValue;
				}
			}
			// not handled: NinjaTrader does the horizontal drag natively
		}

		private void OnMove(object sender, MouseEventArgs e)
		{
			WPoint px = ToPx(e.GetPosition(cc));

			if (dragCandidate && e.LeftButton == MouseButtonState.Pressed)
			{
				if (!dragging && !dragBlocked && Math.Abs(px.Y - dragStartY) >= DragStartPx)
				{
					if (DrawingBusy()) dragBlocked = true;
					else               dragging    = true;
				}

				if (dragging && dragPanel != null && dragPanel.H > 0)
				{
					double range  = dragMax - dragMin;
					double dPrice = (px.Y - dragStartY) * range / dragPanel.H;
					SetScaleFixed(dragScale, dragMax + dPrice, dragMin + dPrice);
					cc.InvalidateVisual();
				}
			}
			else if (dragCandidate)
			{
				EndDrag();
			}
		}

		private void OnLeftUp(object sender, MouseButtonEventArgs e)
		{
			EndDrag();
		}

		private void EndDrag()
		{
			dragCandidate = false;
			dragging      = false;
			dragBlocked   = false;
			dragScale     = null;
			dragPanel     = null;
		}

		private bool DrawingBusy()
		{
			try
			{
				foreach (NinjaTrader.NinjaScript.DrawingTools.DrawingTool dt in DrawObjects.ToList())
				{
					if (dt == null) continue;
					if (dt.IsSelected || dt.DrawingState != NinjaTrader.NinjaScript.DrawingTools.DrawingState.Normal)
						return true;
				}
			}
			catch { }
			return false;
		}
		#endregion

		#region Zoom
		private void SetZoom(double distance)
		{
			distance = Math.Max(MinBarDistance, Math.Min(MaxBarDistance, distance));

			// Width or spacing changed outside MouseFlex (chart settings, native zoom)?
			// Then continue from what is on the chart now, instead of an old remembered width.
			double curDistance = GetBarDistance();
			double curWidth    = GetBarWidth();
			if (curDistance > 0 && curWidth > 0
				&& (widthRatio <= 0 || Differs(curDistance, lastBarDistance) || Differs(curWidth, lastBarWidth)))
				widthRatio = curWidth / curDistance;

			if (!SetBarDistance(distance)) return;

			if (widthRatio > 0)
				SetBarWidth(Math.Max(1.0, distance * widthRatio));

			// read back, because NinjaTrader may round the values
			lastBarDistance = GetBarDistance();
			lastBarWidth    = GetBarWidth();

			cc.InvalidateVisual();
		}

		private static bool Differs(double a, double b)
		{
			return Math.Abs(a - b) > 0.01;
		}

		private void ResetZoom()
		{
			if (defaultBarDistance > 0) SetZoom(defaultBarDistance);
		}

		// Price panel: zoom around the current price. Other panels: around the middle.
		private void ZoomPrice(NTPanel p, int delta)
		{
			ChartScale s = ScaleFor(p);
			if (s == null) return;

			double max = s.MaxValue, min = s.MinValue;
			if (max <= min) return;

			double anchor = (max + min) / 2.0;
			if (p == ChartPanel && ChartBars != null && ChartBars.Count > 0)
				anchor = ChartBars.Bars.GetClose(ChartBars.Count - 1);

			// wheel up = zoom in = smaller price range
			double f = Math.Pow(ZoomPerNotch, -delta / 120.0);
			double newMax = anchor + (max - anchor) * f;
			double newMin = anchor - (anchor - min) * f;

			if (newMax - newMin < 1e-9) return;
			SetScaleFixed(s, newMax, newMin);
			cc.InvalidateVisual();
		}
		#endregion

		protected override void OnRender(ChartControl chartControl, ChartScale chartScale)
		{
			ownScale = chartScale;
			base.OnRender(chartControl, chartScale);
		}

		#region Geometry
		private double ScaleX()
		{
			PresentationSource src = PresentationSource.FromVisual(cc);
			return src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M11 : 1.0;
		}

		private double ScaleY()
		{
			PresentationSource src = PresentationSource.FromVisual(cc);
			return src != null && src.CompositionTarget != null ? src.CompositionTarget.TransformToDevice.M22 : 1.0;
		}

		private WPoint ToPx(WPoint dip)  { return new WPoint(dip.X * ScaleX(), dip.Y * ScaleY()); }
		private double ToDipX(double px) { return px / ScaleX(); }
		private double ToDipY(double px) { return px / ScaleY(); }

		private Zone ZoneAt(WPoint px, out NTPanel panel)
		{
			panel = null;
			double bottom = 0, left = double.MaxValue, right = 0;
			foreach (NTPanel q in cc.ChartPanels)
			{
				bottom = Math.Max(bottom, q.Y + q.H);
				left   = Math.Min(left, q.X);
				right  = Math.Max(right, q.X + q.W);
			}

			if (px.Y > bottom)
				return px.X >= left && px.X <= right ? Zone.TimeAxis : Zone.None;

			foreach (NTPanel q in cc.ChartPanels)
			{
				if (px.Y >= q.Y && px.Y <= q.Y + q.H)
				{
					panel = q;
					if (px.X > q.X + q.W) return Zone.PriceAxis;
					if (px.X >= q.X)      return Zone.Plot;
					return Zone.None;
				}
			}
			return Zone.None;
		}
		#endregion

		#region Scales (NinjaTrader internals via reflection, so it always compiles)
		private List<ChartScale> ScalesOf(NTPanel p)
		{
			List<ChartScale> list;
			if (scaleCache.TryGetValue(p, out list) && list.Count > 0) return list;

			list = new List<ChartScale>();
			if (p == ChartPanel && ownScale != null) list.Add(ownScale);

			const BindingFlags flags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
			for (Type t = p.GetType(); t != null && t != typeof(object); t = t.BaseType)
			{
				foreach (FieldInfo f in t.GetFields(flags))
				{
					object v;
					try { v = f.GetValue(p); } catch { continue; }
					CollectScales(v, list);
				}
				foreach (PropertyInfo pi in t.GetProperties(flags))
				{
					if (pi.GetIndexParameters().Length > 0 || !pi.CanRead) continue;
					object v;
					try { v = pi.GetValue(p, null); } catch { continue; }
					CollectScales(v, list);
				}
			}

			scaleCache[p] = list;
			return list;
		}

		private static void CollectScales(object v, List<ChartScale> list)
		{
			if (v == null) return;
			ChartScale s = v as ChartScale;
			if (s != null) { if (!list.Contains(s)) list.Add(s); return; }

			if (v is string || v is DependencyObject) return;
			IEnumerable en = v as IEnumerable;
			if (en == null) return;
			try
			{
				foreach (object o in en)
				{
					ChartScale cs = o as ChartScale;
					if (cs != null && !list.Contains(cs)) list.Add(cs);
				}
			}
			catch { }
		}

		private ChartScale ScaleFor(NTPanel p)
		{
			List<ChartScale> list = ScalesOf(p);
			ChartScale fallback = null;
			foreach (ChartScale s in list)
			{
				if (s.MaxValue <= s.MinValue) continue;
				object just = GetProp(s, "ScaleJustification");
				if (just != null && just.ToString() == "Right") return s;
				if (fallback == null) fallback = s;
			}
			return fallback ?? list.FirstOrDefault();
		}

		private static bool IsAuto(ChartScale s)
		{
			object v = GetProp(GetProp(s, "Properties"), "YAxisRangeType");
			return v == null || v.ToString() == "Automatic";
		}

		private static void SetScaleAuto(ChartScale s)
		{
			SetProp(GetProp(s, "Properties"), "YAxisRangeType", "Automatic");
		}

		private static void SetScaleFixed(ChartScale s, double max, double min)
		{
			if (s == null || max <= min) return;
			object props = GetProp(s, "Properties");
			SetProp(props, "FixedScaleMax", max);
			SetProp(props, "FixedScaleMin", min);
			SetProp(props, "YAxisRangeType", "Fixed");
		}

		private double GetBarDistance()
		{
			object v = GetProp(cc.Properties, "BarDistance");
			if (v == null)
			{
				if (!warnedBarDistance) { Print("MouseFlex: BarDistance not found – wheel zoom disabled."); warnedBarDistance = true; }
				return -1;
			}
			return Convert.ToDouble(v);
		}

		private bool SetBarDistance(double d)
		{
			return SetProp(cc.Properties, "BarDistance", d);
		}

		private object ChartStyleObj()
		{
			return ChartBars == null ? null : GetProp(GetProp(ChartBars, "Properties"), "ChartStyle");
		}

		private double GetBarWidth()
		{
			object v = GetProp(ChartStyleObj(), "BarWidth");
			return v == null ? -1 : Convert.ToDouble(v);
		}

		private void SetBarWidth(double w)
		{
			SetProp(ChartStyleObj(), "BarWidth", w);
		}

		private static PropertyInfo FindProp(object o, string name)
		{
			if (o == null) return null;
			foreach (PropertyInfo pi in o.GetType().GetProperties(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance))
				if (pi.Name == name && pi.GetIndexParameters().Length == 0) return pi;
			return null;
		}

		private static object GetProp(object o, string name)
		{
			PropertyInfo pi = FindProp(o, name);
			if (pi == null || !pi.CanRead) return null;
			try { return pi.GetValue(o, null); } catch { return null; }
		}

		private static bool SetProp(object o, string name, object value)
		{
			PropertyInfo pi = FindProp(o, name);
			if (pi == null || !pi.CanWrite) return false;
			try
			{
				object v = pi.PropertyType.IsEnum && value is string
					? Enum.Parse(pi.PropertyType, (string)value)
					: Convert.ChangeType(value, pi.PropertyType, CultureInfo.InvariantCulture);
				pi.SetValue(o, v, null);
				return true;
			}
			catch { return false; }
		}
		#endregion
	}
}

#region NinjaScript generated code. Neither change nor remove.

namespace NinjaTrader.NinjaScript.Indicators
{
	public partial class Indicator : NinjaTrader.Gui.NinjaScript.IndicatorRenderBase
	{
		private MouseFlex[] cacheMouseFlex;
		public MouseFlex MouseFlex()
		{
			return MouseFlex(Input);
		}

		public MouseFlex MouseFlex(ISeries<double> input)
		{
			if (cacheMouseFlex != null)
				for (int idx = 0; idx < cacheMouseFlex.Length; idx++)
					if (cacheMouseFlex[idx] != null &&  cacheMouseFlex[idx].EqualsInput(input))
						return cacheMouseFlex[idx];
			return CacheIndicator<MouseFlex>(new MouseFlex(), input, ref cacheMouseFlex);
		}
	}
}

namespace NinjaTrader.NinjaScript.MarketAnalyzerColumns
{
	public partial class MarketAnalyzerColumn : MarketAnalyzerColumnBase
	{
		public Indicators.MouseFlex MouseFlex()
		{
			return indicator.MouseFlex(Input);
		}

		public Indicators.MouseFlex MouseFlex(ISeries<double> input )
		{
			return indicator.MouseFlex(input);
		}
	}
}

namespace NinjaTrader.NinjaScript.Strategies
{
	public partial class Strategy : NinjaTrader.Gui.NinjaScript.StrategyRenderBase
	{
		public Indicators.MouseFlex MouseFlex()
		{
			return indicator.MouseFlex(Input);
		}

		public Indicators.MouseFlex MouseFlex(ISeries<double> input )
		{
			return indicator.MouseFlex(input);
		}
	}
}

#endregion
