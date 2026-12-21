// The flicker check (owner, 2026-12-19: "Whenever I add treatmetn via the quick buttons or procedure buttons or single click, the chart flickers"):
// in the real program on the synthetic dump, with the tooth chart enlarged as staff use it, each action the owner named (a procedure button,
// a Progress Notes checkbox, a treatment entry tab and back) is done once while every control of the Chart module is watched: how many times
// each part of the module is resized, moved, hidden or shown, asked to redraw and painted, and every size the tooth chart took. A part that
// changes size or place and goes back within one action is what a person sees as a flicker. FB-4i (staff report, 2026-12-20: after a tab at
// the top, the Chart's parts are out of place): tabs clicked as the mouse does (Movements, Draw, back to Enter Treatment, and Enter
// Treatment collapsed and expanded), and every part's place compared with the place it had before. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace WindowChecksTests.InProc {
	public static partial class InProcChecks {
		///<summary>What happened to the Chart module's parts during one action, by the module's direct child each control is in.</summary>
		private sealed class ChartWatch {
			private readonly Control _controlChart;
			private readonly Control _toothChart;
			private readonly List<(Control control,string eventName,Delegate handler)> _listHooks=new List<(Control,string,Delegate)>();
			public readonly Dictionary<string,int[]> DictCounts=new Dictionary<string,int[]>();//resized, moved, visibility, invalidated, painted, painted mid-action
			public readonly List<Size> ListToothChartSizes=new List<Size>();
			public int CountLayouts;
			///<summary>True while the action runs: a paint then shows a passing state (FB-4g draws once, after it).</summary>
			public bool IsActionRunning;
			public int CountPaintsMidAction;

			public ChartWatch(Control controlChart,Control toothChart) {
				_controlChart=controlChart;
				_toothChart=toothChart;
			}

			private string GetArea(Control control) {
				Control current=control;
				while(current.Parent!=null && current.Parent!=_controlChart) {
					current=current.Parent;
				}
				return current.Parent==_controlChart ? current.Name : "(outside)";
			}

			private void Count(Control control,int index) {
				string area=GetArea(control);
				if(!DictCounts.TryGetValue(area,out int[]? arrayCounts)) {
					arrayCounts=new int[6];
					DictCounts[area]=arrayCounts;
				}
				arrayCounts[index]++;
				if(index==4 && IsActionRunning) {
					arrayCounts[5]++;
					CountPaintsMidAction++;
				}
			}

			private void Hook(Control control,string eventName,Delegate handler) {
				control.GetType().GetEvent(eventName)!.AddEventHandler(control,handler);
				_listHooks.Add((control,eventName,handler));
			}

			public void Start() {
				ListToothChartSizes.Add(_toothChart.Size);
				foreach(Control control in Ui.AllControls(_controlChart).Where(x => x!=_controlChart)) {
					Control controlHooked=control;
					Hook(control,"SizeChanged",new EventHandler((s,e) => {
						Count(controlHooked,0);
						if(controlHooked==_toothChart) {
							ListToothChartSizes.Add(_toothChart.Size);
						}
					}));
					Hook(control,"LocationChanged",new EventHandler((s,e) => Count(controlHooked,1)));
					Hook(control,"VisibleChanged",new EventHandler((s,e) => Count(controlHooked,2)));
					Hook(control,"Invalidated",new InvalidateEventHandler((s,e) => Count(controlHooked,3)));
					Hook(control,"Paint",new PaintEventHandler((s,e) => Count(controlHooked,4)));
				}
				Hook(_controlChart,"Layout",new LayoutEventHandler((s,e) => CountLayouts++));
			}

			public void Stop() {
				foreach((Control control,string eventName,Delegate handler) in _listHooks) {
					control.GetType().GetEvent(eventName)!.RemoveEventHandler(control,handler);
				}
				_listHooks.Clear();
			}

			public string Describe() {
				return "module layouts "+CountLayouts+"; tooth chart sizes "+string.Join(" > ",ListToothChartSizes.Select(x => x.Width+"x"+x.Height))+"; "
					+string.Join(", ",DictCounts.OrderByDescending(x => x.Value.Sum()).Select(x => x.Key+" [resized "+x.Value[0]+", moved "+x.Value[1]
					+", shown/hidden "+x.Value[2]+", redraw asked "+x.Value[3]+", painted "+x.Value[4]+" ("+x.Value[5]+" while it ran)]"));
			}
		}

		///<summary>One action done while the Chart module is watched; what happened is noted, and the tooth chart's sizes returned.</summary>
		private static ChartWatch WatchChart(Ui ui,CheckResult checkResult,Control controlChart,Control toothChart,string name,Action action) {
			ChartWatch chartWatch=new ChartWatch(controlChart,toothChart);
			long ms=ui.Invoke(() => {
				chartWatch.Start();
				Stopwatch stopwatch=Stopwatch.StartNew();
				chartWatch.IsActionRunning=true;
				try {
					action();
				}
				finally {
					chartWatch.IsActionRunning=false;
				}
				return stopwatch.ElapsedMilliseconds;
			});
			Thread.Sleep(700);//the paints the action asked for
			ui.Invoke(() => chartWatch.Stop());
			checkResult.Note(name+": "+ms+" ms; "+chartWatch.Describe());
			return chartWatch;
		}

		public static void CheckFB6F(Ui ui,CheckResult checkResult) {
			Maximize(ui);
			SelectPatientWhere(ui,checkResult,"SELECT PatNum FROM procedurelog WHERE ProcStatus=2 GROUP BY PatNum ORDER BY COUNT(*) DESC LIMIT 1");
			GoToModule(ui,EnumModuleType.Chart);
			Control controlChart=ModuleControl("controlChart");
			Control toothChart=ui.Invoke(() => (Control)Ui.GetField(controlChart,"toothChartWrapper"));
			//The tooth chart enlarged, as staff keep it (FB-4e)
			ui.Invoke(() => {
				Ui.SetField(controlChart,"_ratioToothChart",1.6);
				Ui.Call(controlChart,"LayoutControls");
			});
			Thread.Sleep(500);
			Size sizeChart=ui.Invoke(() => toothChart.Size);
			checkResult.Note("Tooth chart "+sizeChart.Width+"x"+sizeChart.Height+" before the actions");
			//A procedure button: a periodic exam, which needs no tooth
			ChartWatch chartWatchButton=WatchChart(ui,checkResult,controlChart,toothChart,"Procedure button (D0120)",() =>
				Ui.Call(controlChart,"ProcButtonClicked",null!,new ProcButtonQuick { CodeValue="D0120",Description="Periodic exam" }));
			checkResult.AddShot(ui.Shot(MainHwnd(ui),"FB6F-1-after-button.png"),"The Chart after a procedure button");
			//A Progress Notes checkbox, off and on again
			Control checkShowTP=ui.Invoke(() => (Control)Ui.GetField(controlChart,"checkShowTP"));
			ChartWatch chartWatchCheck=WatchChart(ui,checkResult,controlChart,toothChart,"Checkbox Treatment Plan, off and on",() => {
				//The program's checkbox changes and raises Click on the mouse's press
				Ui.Call(checkShowTP,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,6,6,0));
				Ui.Call(checkShowTP,"OnMouseDown",new MouseEventArgs(MouseButtons.Left,1,6,6,0));
			});
			//A treatment entry tab and back
			Control tabControlProc=ui.Invoke(() => (Control)Ui.GetField(controlChart,"tabControlProc"));
			ChartWatch chartWatchTab=WatchChart(ui,checkResult,controlChart,toothChart,"Tab Missing/Primary and back",() => {
				System.Reflection.PropertyInfo propertyInfo=tabControlProc.GetType().GetProperty("SelectedIndex")!;
				propertyInfo.SetValue(tabControlProc,1);
				propertyInfo.SetValue(tabControlProc,0);
			});
			Size sizeChartAfter=ui.Invoke(() => toothChart.Size);
			checkResult.Expect(sizeChartAfter==sizeChart,"The tooth chart is its size after the actions",sizeChart+" and "+sizeChartAfter);
			//FB-4g: a part painted while the action still runs shows a passing state (the tooth chart at its usual size, a list half filled)
			foreach((string name,ChartWatch chartWatch) in new[] { ("a procedure button",chartWatchButton),("a checkbox",chartWatchCheck) }) {
				checkResult.Expect(chartWatch.CountPaintsMidAction==0,"Nothing of the Chart is painted while "+name+" works; it is drawn once after",
					chartWatch.CountPaintsMidAction+" paints while it ran");
			}
			checkResult.Note("A tab: its pages are hidden and shown by the tab control itself ("+chartWatchTab.CountPaintsMidAction+" paints while it ran)");
			//FB-4i: tabs clicked as the mouse does (the tab control's Selecting): every part of the module where it was, the tooth chart at its size
			Func<Dictionary<string,Rectangle>> funcPlaces=() => ui.Invoke(() => controlChart.Controls.Cast<Control>().Where(x => x.Visible && x.Name!="")
				.GroupBy(x => x.Name).ToDictionary(x => x.Key,x => x.First().Bounds));
			Dictionary<string,Rectangle> dictPlacesBefore=funcPlaces();
			Func<Dictionary<string,Rectangle>,string> funcMoved=dictPlaces => string.Join("; ",dictPlacesBefore.Keys.Union(dictPlaces.Keys)
				.Where(x => !dictPlacesBefore.TryGetValue(x,out Rectangle a) || !dictPlaces.TryGetValue(x,out Rectangle b) || a!=b)
				.Select(x => x+" "+(dictPlacesBefore.TryGetValue(x,out Rectangle a) ? a.ToString() : "hidden")+" > "
				+(dictPlaces.TryGetValue(x,out Rectangle b) ? b.ToString() : "hidden")));
			foreach((int index,string name,string shot) in new[] { (2,"Movements","FB6F-2-tab-movements.png"),(5,"Draw","FB6F-3-tab-draw.png"),
				(0,"Enter Treatment","FB6F-4-tab-enter-treatment.png") })
			{
				ui.Invoke(() => Ui.Call(controlChart,"tabControlProc_Selecting",tabControlProc,index));
				Thread.Sleep(500);
				Dictionary<string,Rectangle> dictPlaces=funcPlaces();
				checkResult.AddShot(ui.Shot(MainHwnd(ui),shot),"The Chart after a click on the tab "+name);
				//The tab control itself changes no place; Ortho's own grids show only with the Ortho tab
				string moved=funcMoved(dictPlaces);
				checkResult.Expect(moved=="","After a click on the tab "+name+" every part of the Chart is where it was",moved);
			}
			Size sizeChartTabs=ui.Invoke(() => toothChart.Size);
			checkResult.Expect(sizeChartTabs==sizeChart,"The tooth chart is its size after the tabs",sizeChart+" and "+sizeChartTabs);
			//Enter Treatment clicked again collapses treatment entry; once more expands it, and every part is back where it was
			int heightTabExpanded=ui.Invoke(() => tabControlProc.Height);
			ui.Invoke(() => Ui.Call(controlChart,"tabControlProc_Selecting",tabControlProc,0));
			Thread.Sleep(500);
			int heightTabCollapsed=ui.Invoke(() => tabControlProc.Height);
			checkResult.AddShot(ui.Shot(MainHwnd(ui),"FB6F-5-treatment-entry-collapsed.png"),"Treatment entry collapsed (Enter Treatment clicked again)");
			checkResult.Expect(heightTabCollapsed<heightTabExpanded,"A click on the open tab collapses treatment entry",
				heightTabExpanded+" and "+heightTabCollapsed);
			checkResult.Expect(ui.Invoke(() => toothChart.Size)==sizeChart,"The tooth chart keeps its size with treatment entry collapsed",
				ui.Invoke(() => toothChart.Size).ToString());
			ui.Invoke(() => Ui.Call(controlChart,"tabControlProc_Selecting",tabControlProc,0));
			Thread.Sleep(500);
			string movedExpanded=funcMoved(funcPlaces());
			checkResult.Expect(movedExpanded=="","Expanded again, every part of the Chart is where it was",movedExpanded);
		}
	}
}
