// DASH-THEME (docs/specs/dash-theme.md): the dashboard's charts on screen in the program's look. The chart library draws its own frame, titles,
// axes and grid lines with the colours and fonts of the designer (Microsoft Sans Serif and Trebuchet MS titles and labels, a 2 px silver
// border, a black plot frame, dark grey grid lines); on screen they take the UiTheme tokens instead: the title in FontTitle and Text, the axis
// labels in FontBody and TextSecondary, the axis lines StrokeStrong, the grid lines Gridline, the plot frame Stroke, the chart and plot area
// SurfaceRaised, and no border of the chart's own (the control's border frames it). The series' colours are the data's and stay.
// Printouts stay as they were (UQ-5 of docs/specs/ui-refresh-plan.md): the print windows copy the chart through its serializer, and
// ApplyPrintLook gives the copy back every value Apply changed (kept in ChartLookClassic on the chart's Tag).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms.DataVisualization.Charting;
using CodeBase;

namespace OpenPmsDentalGraph {
	///<summary>The program's look on a chart on screen, and the chart's own look back on a copy that is printed.</summary>
	public static class ChartLook {
		///<summary>Gives the chart the program's look on screen and keeps what it had for its printed copies (ApplyPrintLook). Call once, after
		///InitializeComponent; calling it again changes nothing. A title font the code sets later goes through SetTitleFont.</summary>
		public static void Apply(Chart chart) {
			if(chart.Tag is ChartLookClassic) {
				return;
			}
			chart.Tag=ChartLookClassic.Read(chart);
			chart.BackColor=UiTheme.GetColor(EnumUiColor.SurfaceRaised);
			chart.BorderlineDashStyle=ChartDashStyle.NotSet;
			chart.BorderlineColor=UiTheme.GetColor(EnumUiColor.Stroke);
			chart.BorderlineWidth=1;
			foreach(Title title in chart.Titles) {
				title.Font=UiTheme.FontTitle;
				title.ForeColor=UiTheme.GetColor(EnumUiColor.Text);
			}
			foreach(ChartArea chartArea in chart.ChartAreas) {
				chartArea.BackColor=UiTheme.GetColor(EnumUiColor.SurfaceRaised);
				chartArea.BackSecondaryColor=UiTheme.GetColor(EnumUiColor.SurfaceRaised);
				chartArea.BorderColor=UiTheme.GetColor(EnumUiColor.Stroke);
				foreach(Axis axis in chartArea.Axes) {
					bool isLabelAutoFit=axis.IsLabelAutoFit;//setting the label font turns the labels' auto fit off: kept as it was
					axis.LabelStyle.Font=UiTheme.FontBody;
					axis.IsLabelAutoFit=isLabelAutoFit;
					//Labels that fit themselves stay at most the body size and break onto two lines before the chart cuts one short ("May '...").
					axis.LabelAutoFitMaxFontSize=(int)System.Math.Round(UiTheme.FontBody.SizeInPoints);
					axis.LabelAutoFitStyle|=LabelAutoFitStyles.WordWrap;
					axis.LabelStyle.ForeColor=UiTheme.GetColor(EnumUiColor.TextSecondary);
					axis.TitleFont=UiTheme.FontBody;
					axis.TitleForeColor=UiTheme.GetColor(EnumUiColor.Text);
					axis.LineColor=UiTheme.GetColor(EnumUiColor.StrokeStrong);
					axis.MajorGrid.LineColor=UiTheme.GetColor(EnumUiColor.Gridline);
					axis.MajorTickMark.LineColor=UiTheme.GetColor(EnumUiColor.StrokeStrong);
				}
			}
			foreach(System.Windows.Forms.DataVisualization.Charting.Legend legend in chart.Legends) {
				legend.Font=UiTheme.FontBody;
				legend.ForeColor=UiTheme.GetColor(EnumUiColor.Text);
				legend.BackColor=UiTheme.GetColor(EnumUiColor.SurfaceRaised);
			}
		}

		///<summary>True when Apply gave the chart the program's look.</summary>
		public static bool IsApplied(Chart chart) {
			return chart.Tag is ChartLookClassic;
		}

		///<summary>Sets a title's font as the code asks for it: kept for the printed copies, while the screen keeps the title token. On a chart
		///without the look the font is set as before.</summary>
		public static void SetTitleFont(Chart chart,string titleName,Font font) {
			if(chart.Tag is ChartLookClassic chartLookClassic) {
				chartLookClassic.DictTitleFonts[titleName]=font;
				return;
			}
			chart.Titles[titleName].Font=font;
		}

		///<summary>The font the code set for a title (the screen shows the title token): what TitleFont gives back.</summary>
		public static Font GetTitleFont(Chart chart,string titleName) {
			if(chart.Tag is ChartLookClassic chartLookClassic && chartLookClassic.DictTitleFonts.TryGetValue(titleName,out Font? font)) {
				return font;
			}
			return chart.Titles[titleName].Font;
		}

		///<summary>Gives a copy of the chart (made through its serializer, to be printed or exported) the look the chart had before Apply: every
		///value Apply changed, by the names of its titles and chart areas. A chart without the look leaves the copy as it is.</summary>
		public static void ApplyPrintLook(Chart chartOnScreen,Chart chartCopy) {
			if(!(chartOnScreen.Tag is ChartLookClassic chartLookClassic)) {
				return;
			}
			chartLookClassic.WriteTo(chartCopy);
		}
	}

	///<summary>What ChartLook.Apply changes on a chart, as the chart had it: written back to the chart's printed copies.</summary>
	public sealed class ChartLookClassic {
		private Color _colorBack;
		private ChartDashStyle _chartDashStyleBorderline;
		private Color _colorBorderline;
		private int _widthBorderline;
		///<summary>Each title's font by the title's name (a title font the code sets later goes here too).</summary>
		public readonly Dictionary<string,Font> DictTitleFonts=new Dictionary<string,Font>();
		private readonly Dictionary<string,Color> _dictTitleColors=new Dictionary<string,Color>();
		private readonly Dictionary<string,AreaLook> _dictAreas=new Dictionary<string,AreaLook>();
		private readonly Dictionary<string,LegendLook> _dictLegends=new Dictionary<string,LegendLook>();

		private sealed class AreaLook {
			public Color ColorBack;
			public Color ColorBackSecondary;
			public Color ColorBorder;
			public readonly List<AxisLook> ListAxes=new List<AxisLook>();
		}

		private sealed class AxisLook {
			public AxisName AxisName;
			public bool IsLabelAutoFit;
			public int LabelAutoFitMaxFontSize;
			public LabelAutoFitStyles LabelAutoFitStyle;
			public Font FontLabel=null!;
			public Color ColorLabel;
			public Font FontTitle=null!;
			public Color ColorTitle;
			public Color ColorLine;
			public Color ColorGrid;
			public Color ColorTick;
		}

		private sealed class LegendLook {
			public Font Font=null!;
			public Color ColorFore;
			public Color ColorBack;
		}

		///<summary>The chart's values that ChartLook.Apply changes.</summary>
		public static ChartLookClassic Read(Chart chart) {
			ChartLookClassic chartLookClassic=new ChartLookClassic();
			chartLookClassic._colorBack=chart.BackColor;
			chartLookClassic._chartDashStyleBorderline=chart.BorderlineDashStyle;
			chartLookClassic._colorBorderline=chart.BorderlineColor;
			chartLookClassic._widthBorderline=chart.BorderlineWidth;
			foreach(Title title in chart.Titles) {
				chartLookClassic.DictTitleFonts[title.Name]=title.Font;
				chartLookClassic._dictTitleColors[title.Name]=title.ForeColor;
			}
			foreach(ChartArea chartArea in chart.ChartAreas) {
				AreaLook areaLook=new AreaLook {
					ColorBack=chartArea.BackColor,
					ColorBackSecondary=chartArea.BackSecondaryColor,
					ColorBorder=chartArea.BorderColor,
				};
				foreach(Axis axis in chartArea.Axes) {
					areaLook.ListAxes.Add(new AxisLook {
						AxisName=axis.AxisName,
						IsLabelAutoFit=axis.IsLabelAutoFit,
						LabelAutoFitMaxFontSize=axis.LabelAutoFitMaxFontSize,
						LabelAutoFitStyle=axis.LabelAutoFitStyle,
						FontLabel=axis.LabelStyle.Font,
						ColorLabel=axis.LabelStyle.ForeColor,
						FontTitle=axis.TitleFont,
						ColorTitle=axis.TitleForeColor,
						ColorLine=axis.LineColor,
						ColorGrid=axis.MajorGrid.LineColor,
						ColorTick=axis.MajorTickMark.LineColor,
					});
				}
				chartLookClassic._dictAreas[chartArea.Name]=areaLook;
			}
			foreach(System.Windows.Forms.DataVisualization.Charting.Legend legend in chart.Legends) {
				chartLookClassic._dictLegends[legend.Name]=new LegendLook { Font=legend.Font,ColorFore=legend.ForeColor,ColorBack=legend.BackColor };
			}
			return chartLookClassic;
		}

		///<summary>Writes the values back on a chart (a copy of the chart they were read from): its titles, chart areas and legends by name.</summary>
		public void WriteTo(Chart chart) {
			chart.BackColor=_colorBack;
			chart.BorderlineDashStyle=_chartDashStyleBorderline;
			chart.BorderlineColor=_colorBorderline;
			chart.BorderlineWidth=_widthBorderline;
			foreach(Title title in chart.Titles) {
				if(DictTitleFonts.TryGetValue(title.Name,out Font? font)) {
					title.Font=font;
				}
				if(_dictTitleColors.TryGetValue(title.Name,out Color color)) {
					title.ForeColor=color;
				}
			}
			foreach(ChartArea chartArea in chart.ChartAreas) {
				if(!_dictAreas.TryGetValue(chartArea.Name,out AreaLook? areaLook)) {
					continue;
				}
				chartArea.BackColor=areaLook.ColorBack;
				chartArea.BackSecondaryColor=areaLook.ColorBackSecondary;
				chartArea.BorderColor=areaLook.ColorBorder;
				foreach(Axis axis in chartArea.Axes) {
					AxisLook? axisLook=areaLook.ListAxes.Find(x => x.AxisName==axis.AxisName);
					if(axisLook==null) {
						continue;
					}
					axis.LabelStyle.Font=axisLook.FontLabel;
					axis.IsLabelAutoFit=axisLook.IsLabelAutoFit;
					axis.LabelAutoFitMaxFontSize=axisLook.LabelAutoFitMaxFontSize;
					axis.LabelAutoFitStyle=axisLook.LabelAutoFitStyle;
					axis.LabelStyle.ForeColor=axisLook.ColorLabel;
					axis.TitleFont=axisLook.FontTitle;
					axis.TitleForeColor=axisLook.ColorTitle;
					axis.LineColor=axisLook.ColorLine;
					axis.MajorGrid.LineColor=axisLook.ColorGrid;
					axis.MajorTickMark.LineColor=axisLook.ColorTick;
				}
			}
			foreach(System.Windows.Forms.DataVisualization.Charting.Legend legend in chart.Legends) {
				if(!_dictLegends.TryGetValue(legend.Name,out LegendLook? legendLook)) {
					continue;
				}
				legend.Font=legendLook.Font;
				legend.ForeColor=legendLook.ColorFore;
				legend.BackColor=legendLook.ColorBack;
			}
		}
	}
}
