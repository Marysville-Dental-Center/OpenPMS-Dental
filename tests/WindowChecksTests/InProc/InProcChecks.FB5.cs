// FB-4 follow-up (staff report, 2026-12-19): the tooth chart does not grow when its grip is dragged, Progress Notes ("Default View") became
// narrower with a sideways scroll bar, and a right-click in a group note offers neither the Group Note window nor an Auto Note. FB5T drags the
// grip in the real program on the synthetic dump, as the mouse does (the grip's own MouseDown, MouseMove and MouseUp, the pointer stepping to
// the module's lower right corner), and records the tooth chart's size, each part beside it and what limits the chart. FB5G opens a group note
// by a click in its lines and opens the note's right-click menu there. FB5C opens the crash window with a message as long as the one staff saw
// (the error, the API's reason and the crash report's path), to see its first line whole. FB-4i (staff report, 2026-12-20: the frame lags
// and many of its lines show at once): FB5T also counts what of the module draws while the grip is dragged. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDentalBusiness;

namespace WindowChecksTests.InProc {
	public static partial class InProcChecks {
		public static void CheckFB5T(Ui ui,CheckResult checkResult) {
			Maximize(ui);
			SelectPatientWhere(ui,checkResult,"SELECT PatNum FROM procedurelog WHERE ProcStatus=2 GROUP BY PatNum ORDER BY COUNT(*) DESC LIMIT 1");
			GoToModule(ui,EnumModuleType.Chart);
			Control controlChart=ModuleControl("controlChart");
			Control toothChart=ui.Invoke(() => (Control)Ui.GetField(controlChart,"toothChartWrapper"));
			Control panelGridProg=ui.Invoke(() => (Control)Ui.GetField(controlChart,"panelGridProg"));
			Control gridProg=ui.Invoke(() => (Control)Ui.GetField(controlChart,"gridProg"));
			Func<string> funcDescribe=() => ui.Invoke(() => "module "+controlChart.ClientSize.Width+"x"+controlChart.ClientSize.Height
				+", tooth chart "+toothChart.Bounds+", Progress Notes "+panelGridProg.Bounds+" (grid "+gridProg.Width+", columns "
				+Ui.Call(gridProg,"GetIdealWidth")+", sideways bar "+Ui.GetField(gridProg,"HScrollVisible")+")");
			//Back to the usual size first, as a double-click on the grip does
			ui.Invoke(() => {
				Ui.Call(controlChart,"ToothChart_PlaceGrip");
				Ui.Call(controlChart,"panelToothChartGrip_DoubleClick",Ui.GetField(controlChart,"_panelToothChartGrip"),EventArgs.Empty);
			});
			Thread.Sleep(300);
			string before=funcDescribe();
			checkResult.Note("At its usual size: "+before);
			Size sizeChartBefore=ui.Invoke(() => toothChart.Size);
			int widthProgBefore=ui.Invoke(() => panelGridProg.Width);
			checkResult.AddShot(ui.Shot(MainHwnd(ui),"FB5T-1-usual-size.png"),"The Chart, the tooth chart at its usual size");
			//What limits the chart: each part ToothChartResize moves, its place and the largest ratio it allows
			ui.Invoke(() => {
				Rectangle rectangleLayout=(Rectangle)Ui.GetField(controlChart,"_rectangleToothChartLayout");
				var listParts=((System.Collections.IEnumerable)Ui.GetField(controlChart,"_listToothChartParts")).Cast<object>().ToList();
				Size sizeModule=controlChart.ClientSize;
				checkResult.Note("Layout rectangle "+rectangleLayout+"; height room "
					+(1+(sizeModule.Height-rectangleLayout.Bottom)/(double)rectangleLayout.Height).ToString("0.###",CultureInfo.InvariantCulture));
				foreach(object tuple in listParts) {
					Control control=(Control)tuple.GetType().GetField("Item1")!.GetValue(tuple)!;
					ToothChartPart part=(ToothChartPart)tuple.GetType().GetField("Item2")!.GetValue(tuple)!;
					double ratio=ToothChartResize.GetRatioMaximum(rectangleLayout,new[] { part },sizeModule);
					checkResult.Note("Part "+control.Name+" "+part.Bounds+" "+ToothChartResize.GetPlace(rectangleLayout,part)+" anchoredBottom="
						+part.IsAnchoredBottom+" anchoredTop="+part.IsAnchoredTop+" hMin="+part.HeightMinimum+" wMin="+part.WidthMinimum
						+" allows ratio "+ratio.ToString("0.###",CultureInfo.InvariantCulture));
				}
			});
			//The drag: down on the grip, the pointer stepped to the module's lower right corner, up
			ui.Invoke(() => {
				Control grip=(Control)Ui.GetField(controlChart,"_panelToothChartGrip");
				Ui.Call(controlChart,"panelToothChartGrip_MouseDown",grip,new MouseEventArgs(MouseButtons.Left,1,4,4,0));
			});
			//FB-4i: what of the module moves or draws while the grip is dragged (the mouse-down's layout is done before the watch starts)
			Thread.Sleep(500);
			ChartWatch chartWatchDrag=new ChartWatch(controlChart,toothChart);
			ui.Invoke(() => chartWatchDrag.Start());
			Point pointStart=ui.Invoke(() => new Point(toothChart.Right,toothChart.Bottom));
			Point pointEnd=ui.Invoke(() => new Point(controlChart.ClientSize.Width-2,controlChart.ClientSize.Height-2));
			for(int step=1;step<=20;step++) {
				Point pointModule=new Point(pointStart.X+(pointEnd.X-pointStart.X)*step/20,pointStart.Y+(pointEnd.Y-pointStart.Y)*step/20);
				ui.Invoke(() => {
					Control grip=(Control)Ui.GetField(controlChart,"_panelToothChartGrip");
					Point pointGrip=grip.PointToClient(controlChart.PointToScreen(pointModule));
					Ui.Call(controlChart,"panelToothChartGrip_MouseMove",grip,new MouseEventArgs(MouseButtons.Left,0,pointGrip.X,pointGrip.Y,0));
				});
				Thread.Sleep(30);
			}
			//FB-4f (2026-12-19: the drag lagged): while the grip is held, only a frame shows the new size; the module is laid out when it is let go
			Thread.Sleep(300);
			Size sizeChartDuring=ui.Invoke(() => toothChart.Size);
			ui.Invoke(() => chartWatchDrag.Stop());
			checkResult.Note("While dragged: "+chartWatchDrag.Describe());
			//FB-4i: the frame is a window of its own over the module, in screen pixels
			Rectangle rectangleOutline=ui.Invoke(() => Ui.GetField(controlChart,"_toothChartDragFrame") is NativeWindow nativeWindow
				&& nativeWindow.Handle!=IntPtr.Zero ? controlChart.RectangleToClient((Rectangle)nativeWindow.GetType().GetProperty("BoundsScreen")!
				.GetValue(nativeWindow)!) : Rectangle.Empty);
			checkResult.Note("While dragged: tooth chart "+sizeChartDuring+", frame "+rectangleOutline);
			checkResult.AddShot(ui.Shot(MainHwnd(ui),"FB5T-2a-dragging.png"),"The grip held at the module's corner: the frame shows the new size");
			checkResult.Expect(sizeChartDuring==sizeChartBefore,"While the grip is dragged the module is not laid out",
				sizeChartBefore+" and "+sizeChartDuring);
			checkResult.Expect(rectangleOutline.Width>=sizeChartBefore.Width*1.3,"While the grip is dragged a frame shows the new size",
				rectangleOutline.ToString());
			//FB-4i: nothing in the module moves, is resized or is asked to draw while the frame moves (the tooth chart drew again under the old
			//frame's edges at each step)
			int countChanges=chartWatchDrag.DictCounts.Values.Sum(x => x[0]+x[1]+x[2]+x[3]);
			int countToothChartPaints=chartWatchDrag.DictCounts.TryGetValue(toothChart.Name,out int[]? arrayCountsChart) ? arrayCountsChart[4] : 0;
			checkResult.Expect(countChanges==0,"While the grip is dragged nothing of the module moves, is resized or is asked to draw",
				countChanges+" changes");
			checkResult.Expect(countToothChartPaints==0,"While the grip is dragged the tooth chart is not drawn again",
				countToothChartPaints+" paints");
			ui.Invoke(() => {
				Control grip=(Control)Ui.GetField(controlChart,"_panelToothChartGrip");
				Ui.Call(controlChart,"panelToothChartGrip_MouseUp",grip,new MouseEventArgs(MouseButtons.Left,1,0,0,0));
			});
			Thread.Sleep(500);
			string after=funcDescribe();
			checkResult.Note("Dragged to the corner: "+after+"; ratio "+ui.Invoke(() => Ui.GetField(controlChart,"_ratioToothChart")));
			checkResult.AddShot(ui.Shot(MainHwnd(ui),"FB5T-2-dragged.png"),"The tooth chart dragged to the module's corner");
			Size sizeChartAfter=ui.Invoke(() => toothChart.Size);
			checkResult.Expect(sizeChartAfter.Width>=sizeChartBefore.Width*1.3,"The tooth chart grows when its grip is dragged",
				sizeChartBefore+" to "+sizeChartAfter);
			//Back to the usual size, so the check leaves the user's size as it found it
			ui.Invoke(() => Ui.Call(controlChart,"panelToothChartGrip_DoubleClick",Ui.GetField(controlChart,"_panelToothChartGrip"),EventArgs.Empty));
			Thread.Sleep(300);
			int widthProgReset=ui.Invoke(() => panelGridProg.Width);
			checkResult.Expect(widthProgReset==widthProgBefore,"Progress Notes is its usual width again after a double-click on the grip",
				widthProgBefore+" and "+widthProgReset);
		}

		///<summary>The crash window (unhandled-exception form) with a four-line message, as the program showed Treatment Plan's refusal; closed.
		///</summary>
		public static void CheckFB5C(Ui ui,CheckResult checkResult) {
			string message="Critical Error: The request is not valid\r\nProcedures[0].Procedure.AptNum: a key, or null\r\n\r\n"
				+"A crash report was saved for support: %LOCALAPPDATA%\\OpenPMS-Dental\\CrashReports\\crash-20261219-115031-891-2316.txt";
			Exception exception=new OpenPmsDentalBusiness.Api.ApiException("previewClaimEstimates",400,"validation_failed","","The request is not valid");
			Ui.Opened opened=ui.Open("The crash window",() => FriendlyException.Show(message,exception,isUnhandledException:true));
			if(!opened.IsOpen) {
				checkResult.Fail("The crash window did not open");
				return;
			}
			Thread.Sleep(1500);//WPF draws the window's content after it is shown
			System.Windows.FrameworkElement? frameworkElement=ui.GetFrm(opened.Hwnd);
			checkResult.AddShot(frameworkElement==null ? ui.Shot(opened.Hwnd,"FB5C-1-crash-window.png") : ui.ShotElement(frameworkElement,"FB5C-1-crash-window.png"),
				"The crash window with a four-line message");
			if(frameworkElement!=null) {
				//Measured, as a picture needs WPF drawing on a screen: the message's label at least as tall as its wrapped text
				string sizes=ui.Invoke(() => {
					WpfControls.UI.Label label=(WpfControls.UI.Label)frameworkElement.FindName("labelFriendlyMessage");
					System.Windows.Controls.TextBlock textBlock=(System.Windows.Controls.TextBlock)Ui.GetField(label,"textBlock");
					textBlock.Measure(new System.Windows.Size(label.Width,double.PositiveInfinity));
					return Math.Ceiling(textBlock.DesiredSize.Height).ToString(CultureInfo.InvariantCulture)+" "+label.Height.ToString(CultureInfo.InvariantCulture);
				});
				string[] arraySizes=sizes.Split(' ');
				checkResult.Expect(double.Parse(arraySizes[1],CultureInfo.InvariantCulture)>=double.Parse(arraySizes[0],CultureInfo.InvariantCulture),
					"The crash window's message fits its label: nothing cut (text "+arraySizes[0]+" high, label "+arraySizes[1]+")");
			}
			checkResult.Expect(ui.Close(opened.Hwnd),"The crash window closes");
		}

		///<summary>A group note made on the latest visit of the patient with the most completed procedures, opened for typing as a click in its lines
		///opens it; its right-click menu there, and the list's menu on its row.</summary>
		public static void CheckFB5G(Ui ui,CheckResult checkResult) {
			Maximize(ui);
			long patNum=PIn.Long(DataCore.GetScalar("SELECT PatNum FROM procedurelog WHERE ProcStatus=2 GROUP BY PatNum ORDER BY COUNT(*) DESC LIMIT 1"));
			long procNumGroup=ui.Invoke(() => {
				List<Procedure> listProcedures=Procedures.Refresh(patNum).FindAll(x => x.ProcStatus==ProcStat.C);
				DateTime dateVisit=listProcedures.Max(x => x.ProcDate);
				listProcedures=listProcedures.FindAll(x => x.ProcDate==dateVisit);
				Procedure procedureGroup=new Procedure { PatNum=patNum,ProcStatus=ProcStat.EC,DateEntryC=dateVisit,ProcDate=dateVisit,
					ProvNum=listProcedures[0].ProvNum,CodeNum=ProcedureCodes.GetCodeNum(ProcedureCodes.GroupProcCode) };
				Procedures.Insert(procedureGroup);
				foreach(Procedure procedure in listProcedures) {
					ProcGroupItems.Insert(new ProcGroupItem { ProcNum=procedure.ProcNum,GroupNum=procedureGroup.ProcNum });
				}
				ProcNotes.Insert(new ProcNote { PatNum=patNum,ProcNum=procedureGroup.ProcNum,UserNum=Security.CurUser.UserNum,
					Note="Recall visit. Exam and adult prophy.",EntryDateTime=DateTime.Now });
				return procedureGroup.ProcNum;
			});
			SelectPatientWhere(ui,checkResult,"SELECT "+POut.Long(patNum));
			GoToModule(ui,EnumModuleType.Chart);
			Control controlChart=ModuleControl("controlChart");
			int rowGroup=ui.Invoke(() => (int)Ui.Call(controlChart,"NoteRow_FindRowIndex",procNumGroup));
			bool isOpen=rowGroup>=0 && ui.Invoke(() => (bool)Ui.Call(controlChart,"NoteRow_Open",rowGroup,null));
			if(!isOpen) {
				checkResult.Fail("The group note does not open for typing (row "+rowGroup+"); its menu was not checked");
				return;
			}
			Thread.Sleep(500);
			//The typing box's right-click menu, opened where a right-click in the note opens it
			Control textNote=ui.Invoke(() => (Control)Ui.GetField(controlChart,"_textNoteRow"));
			List<string> listItems=ui.Invoke(() => {
				ContextMenuStrip contextMenuStrip=textNote.ContextMenuStrip!;
				contextMenuStrip.Show(textNote,new Point(textNote.Width/3,Math.Min(textNote.Height/2,12)));
				Application.DoEvents();
				return contextMenuStrip.Items.Cast<ToolStripItem>().Where(x => x.Visible && !(x is ToolStripSeparator))
					.Select(x => x.Text+(x.Enabled ? "" : " (off)")).ToList();
			});
			checkResult.AddShot(ui.ShotDraw(ui.Invoke(() => (Control)textNote.ContextMenuStrip!),"FB5G-1-note-menu.png"),"The group note's right-click menu");
			ui.Invoke(() => textNote.ContextMenuStrip!.Close());
			checkResult.Note("The note's menu: "+string.Join(", ",listItems));
			checkResult.Expect(listItems.Contains("Insert Auto Note..."),"The note's right-click menu has Insert Auto Note...",string.Join(", ",listItems));
			checkResult.Expect(listItems.Contains("Open Group Note..."),"The note's right-click menu has Open Group Note...",string.Join(", ",listItems));
			//Open Group Note... opens the Group Note window on the note: its procedures and Auto Note
			Ui.Opened opened=ui.Open("The note's menu > Open Group Note...",() => {
				((ToolStripMenuItem)Ui.GetField(controlChart,"_menuItemBoxGroupNote")).PerformClick();
			});
			//The window is shown modally from the posted click, so the check reads it from its picture (its procedures, Auto Note), not its controls
			InspectWindow(ui,checkResult,opened,"FormProcGroup","FB5G-2-group-note-window.png",close:true);
			int countGroups=PIn.Int(DataCore.GetScalar("SELECT COUNT(*) FROM procedurelog WHERE ProcNum="+POut.Long(procNumGroup)+" AND ProcStatus!=6"));
			checkResult.Expect(countGroups==1,"Cancel in the Group Note window keeps the group note");
			//The list's menu on the group note's row: its item that opens the window says so
			string textItem=ui.Invoke(() => {
				OpenPmsDental.UI.GridOld gridProg=(OpenPmsDental.UI.GridOld)Ui.GetField(controlChart,"gridProg");
				int row=(int)Ui.Call(controlChart,"NoteRow_FindRowIndex",procNumGroup);
				gridProg.SetAll(false);
				gridProg.SetSelected(row,true);
				Ui.Call(controlChart,"menuProgRight_Popup",Ui.GetField(controlChart,"menuProgRight"),new System.ComponentModel.CancelEventArgs());
				return ((ToolStripMenuItem)Ui.GetField(controlChart,"_menuItemNoteEditProc")).Text;
			});
			checkResult.Expect(textItem=="Open Group Note...","The list's menu on a group note's row says Open Group Note...",textItem);
		}
	}
}
