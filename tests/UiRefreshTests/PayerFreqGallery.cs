// The gallery of PAYER-FREQ (docs/specs/payer-history-frequencies.md, sections 1.1 to 1.3, 1.5 and 1.6; docs/port-notes/PAYER-FREQ.md): Edit Appointment's
// Read Payer History button with each status line (states payerfreq-read, payerfreq-waiting, payerfreq-unread, payerfreq-missed, payerfreq-none:
// listed with no line, payerfreq-disabled: a user without Insurance Verification), and the Alerts window's line under Open for the two alerts that
// open the Treatment Plan module (payerfreq-alert-tp, the Patients and appointments tab) and Preferences on Treat Plan (payerfreq-alert-setup, the
// Setup tab), as FitGallery draws them. FitGallery runs no Load and has no database, so the window's own methods are called by name
// (PayerHistory_AddControls, PayerHistory_ApplyButton, PayerHistory_ShowLine), the lines made by PayerHistoryClient. OPMS_PAYERFREQ_BEFORE=1 leaves
// the windows as main shows them (no button; the two alerts as main reads them: an action it does not know opens by Resource, here none).
// Sections 1.5 and 1.6: the Treatment Plan module's rows with their reason (state payerfreq-tp; before: none), and, in the opt-in test
// Gallery_PayerFreqPictures (OPMS_PAYERFREQ_GALLERY), an appointment with a "$" or "?" mark and its bubble line, and the row's tooltip.
// Fictional values only; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using ClaimProc=OpenPmsDentalBusiness.ClaimProc;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of Edit Appointment, the Alerts window and the Treatment Plan module for PAYER-FREQ (FitGallery, after its
	///sample content), and the pictures FitGallery does not draw.</summary>
	[TestClass]
	public class PayerFreqGallery {
		public const string WINDOW_APPT="OpenPmsDental.FormApptEdit";
		public const string WINDOW_ALERTS="OpenPmsDental.FormAlerts";
		public const string STATE_PREFIX="payerfreq-";
		public const string STATE_ALERT_TP="payerfreq-alert-tp";
		public const string STATE_ALERT_SETUP="payerfreq-alert-setup";
		public const string WINDOW_TREAT="OpenPmsDental.ControlTreat";
		public const string STATE_TREAT="payerfreq-tp";
		///<summary>Opt-in: the folder of Gallery_PayerFreqPictures.</summary>
		public const string VARIABLE_FOLDER="OPMS_PAYERFREQ_GALLERY";
		///<summary>"1": the before pictures, the windows as main shows them.</summary>
		public const string VARIABLE_BEFORE="OPMS_PAYERFREQ_BEFORE";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private static readonly CultureInfo _cultureUs=CultureInfo.GetCultureInfo("en-US");
		private static readonly string[] _arrayApptStates={ "read","waiting","unread","missed","none","disabled" };

		public static bool IsState(string window,string state) {
			if(window==WINDOW_APPT) {
				return state.StartsWith(STATE_PREFIX,StringComparison.Ordinal) && _arrayApptStates.Contains(state.Substring(STATE_PREFIX.Length));
			}
			if(window==WINDOW_TREAT) {
				return state==STATE_TREAT;
			}
			return window==WINDOW_ALERTS && (state==STATE_ALERT_TP || state==STATE_ALERT_SETUP);
		}

		public static void Prepare(Control root,string window,string state) {
			if(!IsState(window,state)) {
				return;
			}
			bool isBefore=Environment.GetEnvironmentVariable(VARIABLE_BEFORE)=="1";
			if(window==WINDOW_TREAT) {
				PrepareTreat(root,isBefore);
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			if(window==WINDOW_APPT) {
				PrepareAppt(form,state.Substring(STATE_PREFIX.Length),isBefore);
			}
			else {
				PrepareAlerts(form,state,isBefore);
			}
		}

		private static object Get(Form form,string name) {
			return form.GetType().GetField(name,FLAGS)?.GetValue(form) ?? throw new MissingFieldException(form.GetType().Name,name);
		}

		///<summary>The check as listWorkflowFrequencyChecks gives it for the state (fictional appointment 77 of patient 5, a visit on 12/21/2026).
		///</summary>
		public static WorkflowFrequencyCheck? MakeCheck(string state) {
			string apiState=state switch {
				"read" => PayerHistoryClient.StateRead,
				"waiting" => PayerHistoryClient.StateWaiting,
				"unread" => PayerHistoryClient.StateUnread,
				"missed" => PayerHistoryClient.StateMissed,
				_ => "",
			};
			if(apiState=="") {
				return null;
			}
			return new WorkflowFrequencyCheck { AptNum=77,PatNum=5,AptDateTime=new DateTimeOffset(new DateTime(2026,12,21,9,0,0,DateTimeKind.Local)),
				State=apiState,PatientOwes=apiState==PayerHistoryClient.StateRead ? 508m : 0m,
				DateTimeRead=apiState==PayerHistoryClient.StateRead ? new DateTimeOffset(new DateTime(2026,12,18,9,5,0,DateTimeKind.Local)) : (DateTimeOffset?)null };
		}

		///<summary>The button aligned with Ins Plan 1 and the state's line; disabled: no Insurance Verification. Before: main has no button.</summary>
		private static void PrepareAppt(Form form,string state,bool isBefore) {
			((Control)Get(form,"textInsPlan1")).Text="Example Dental Plan";
			((Control)Get(form,"textInsPlan2")).Text="";
			MethodInfo? methodInfoAdd=form.GetType().GetMethod("PayerHistory_AddControls",FLAGS);
			if(isBefore || methodInfoAdd==null) {
				return;
			}
			methodInfoAdd.Invoke(form,null);
			bool isDisabled=state=="disabled";
			PayerHistoryButton payerHistoryButton=PayerHistoryClient.GetButton(true,!isDisabled,true,true);
			form.GetType().GetMethod("PayerHistory_ApplyButton",FLAGS,null,new[] { typeof(PayerHistoryButton) },null)!.Invoke(form,new object[] { payerHistoryButton });
			string line=PayerHistoryClient.GetLine(MakeCheck(state),_cultureUs);
			form.GetType().GetMethod("PayerHistory_ShowLine",FLAGS)!.Invoke(form,new object[] { line });
			//Added after FitGallery's font pass (which scales each control's font as Windows does at the gallery's scale): the button takes the scaled
			//font of the Save button and the line that of the appointment note's label, as their fonts are at that scale in the program.
			((Control)Get(form,"_butPayerHistory")).Font=((Control)Get(form,"butSave")).Font;
			((Control)Get(form,"_labelPayerHistory")).Font=((Control)Get(form,"labelApptNote")).Font;
		}

		///<summary>The API's two alerts that open PAYER-FREQ's windows, first in the list; before, as main reads them (no Action it knows).</summary>
		public static List<WorkflowAlert> GetWorkflowAlerts(bool isBefore) {
			DateTimeOffset dateTimeRaised=new DateTimeOffset(2026,12,19,16,0,0,TimeSpan.Zero);
			WorkflowAlert workflowAlertOwes=new WorkflowAlert { AlertNum=301,Kind="NeedsPerson",Severity="Warning",State="Open",Code="frequency_patient_owes.77",
				Source="workflow",Title="Patient owes $508.00 at a visit: a crown and a cleaning are over the payer's frequency limits",
				Detail="The payer's history shows a crown on tooth 3 on 3/2/2023 and two cleanings this benefit year.\nThe estimates are recomputed.",
				Action=isBefore ? null : AlertList.ActionOpenTreatPlan,ActionKeys=new WorkflowAlertActionKeys { PatNum=5,AptNum=77 },Occurrences=1,
				DateTimeRaised=dateTimeRaised };
			WorkflowAlert workflowAlertOff=new WorkflowAlert { AlertNum=302,Kind="NeedsPerson",Severity="Warning",State="Open",Code="frequency_checks_off",
				Source="workflow",Title="Turn on Freq Limit: the estimates do not show the payer's frequency limits",
				Detail="In Setup > Preferences > Treat Plan - General > Frequency Limitations, turn on Freq Limit.",
				Action=isBefore ? null : AlertList.ActionOpenSetup,ActionKeys=new WorkflowAlertActionKeys { SetupWindow="PreferencesTreatPlan" },Occurrences=1,
				DateTimeRaised=dateTimeRaised.AddMinutes(-5) };
			List<WorkflowAlert> listAlerts=new List<WorkflowAlert> { workflowAlertOwes,workflowAlertOff };
			listAlerts.AddRange(AlertOpenGallery.GetWorkflowAlerts());
			return listAlerts;
		}

		///<summary>The Alerts window as AlertOpenGallery fills it, with the two alerts: on Patients and appointments the patient owes (Window to open:
		///Treatment Plan), on Setup Freq Limit off (Preferences, Treat Plan - General). Before: the same rows on All (main reads no Open for them).
		///</summary>
		private static void PrepareAlerts(Form form,string state,bool isBefore) {
			DesignSheetWindows.IsGridPaintedAtDpi=true;
			DesignSheetWindows.IsTabControlPaintedAtDpi=true;
			Type type=form.GetType();
			type.GetField("ListAlertItems",FLAGS)!.SetValue(form,AlertOpenGallery.GetProgramAlerts());
			type.GetField("ListAlertReads",FLAGS)!.SetValue(form,new List<AlertRead>());
			type.GetField("AlertListWorkflow",FLAGS)!.SetValue(form,ChAuto2Gallery.MakeWorkflow());
			type.GetField("_listWorkflowAlerts",FLAGS)!.SetValue(form,GetWorkflowAlerts(isBefore));
			type.GetMethod("MakeCheckMine",FLAGS)!.Invoke(form,null);
			Control checkMine=(Control)type.GetField("_checkMine",FLAGS)!.GetValue(form)!;
			checkMine.Font=((Control)type.GetField("label1",FLAGS)!.GetValue(form)!).Font;
			int indexTab=isBefore ? 0 : state==STATE_ALERT_SETUP ? 3 : 2;
			object? tabAlerts=type.GetField("tabAlerts",FLAGS)?.GetValue(form);
			if(tabAlerts!=null) {
				tabAlerts.GetType().GetProperty("SelectedIndex")!.SetValue(tabAlerts,indexTab);
			}
			type.GetMethod("FillGrid",FLAGS)!.Invoke(form,null);
			long alertNumSelected=state==STATE_ALERT_SETUP ? 302 : 301;
			System.Collections.IList listRows=(System.Collections.IList)type.GetField("_listRows",FLAGS)!.GetValue(form)!;
			int index=0;
			for(int i=0;i<listRows.Count;i++) {
				if(((AlertListRow)listRows[i]!).WorkflowAlert?.AlertNum==alertNumSelected) {
					index=i;
				}
			}
			object grid=type.GetField("gridMain",FLAGS)!.GetValue(form)!;
			grid.GetType().GetMethod("SetSelected",new[] { typeof(int),typeof(bool) })!.Invoke(grid,new object[] { index,true });
			type.GetField("_gridNum",FLAGS)!.SetValue(form,index);
			type.GetMethod("UpdateButtons",FLAGS)!.Invoke(form,null);
		}

		#region 1.5 The Treatment Plan row
		///<summary>The module's rows (fictional): code, tooth, description, fee, primary insurance, patient, and the estimate behind the reason: the
		///program's "Frequency Limitation", the API's override note, or none.</summary>
		private static readonly string[][] _arrayTreatRows={
			new[] { "D1110","","Prophylaxis - adult","95.00","0.00","95.00","program" },
			new[] { "D0210","","Intraoral - complete series","150.00","0.00","150.00","api" },
			new[] { "D2740","3","Crown, ceramic","1,250.00","625.00","625.00","" },
			new[] { "D0120","","Periodic evaluation","65.00","52.00","13.00","" },
		};
		public const string NoteApiYears="Frequency limit 2 per 3 years, last 03/04/2025, per the payer";

		public static TpFrequencyReason GetTreatReason(string kind) {
			if(kind=="program") {
				return TpFrequencyReason.Get(new ClaimProc { EstimateNote="Frequency Limitation",InsEstTotalOverride=-1 },null);
			}
			if(kind=="api") {
				return TpFrequencyReason.Get(new ClaimProc { EstimateNote="",InsEstTotalOverride=0,Remarks=NoteApiYears },null);
			}
			return TpFrequencyReason.None;
		}

		///<summary>The module's procedure grid with its default columns and four fictional procedures; after, the two at $0 for a limit say why on their
		///description (TpFrequencyReason, as TreatmentPlanModules adds it). The tooltip is Gallery_PayerFreqPictures' picture.</summary>
		private static void PrepareTreat(Control root,bool isBefore) {
			DesignSheetWindows.IsGridPaintedAtDpi=true;//the grid at the gallery's scale, as the program paints it
			GridOD gridMain=(GridOD)(root.GetType().GetField("gridMain",FLAGS)!.GetValue(root)!);
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn("Predet",92,HorizontalAlignment.Center));
			gridMain.Columns.Add(new GridColumn("Done",50));
			gridMain.Columns.Add(new GridColumn("Priority",50));
			gridMain.Columns.Add(new GridColumn("Tth",40));
			gridMain.Columns.Add(new GridColumn("Surf",46));
			gridMain.Columns.Add(new GridColumn("Code",50));
			gridMain.Columns.Add(new GridColumn("Sub",28));
			gridMain.Columns.Add(new GridColumn("Description",189));
			gridMain.Columns.Add(new GridColumn("Fee",52,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn("Allowed",53,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn("Pri Ins",52,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn("Sec Ins",52,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn("DPlan",50,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn("Discount",56,HorizontalAlignment.Right));
			gridMain.Columns.Add(new GridColumn("Pat",52,HorizontalAlignment.Right));
			gridMain.ListGridRows.Clear();
			gridMain.Title="Procedures";
			foreach(string[] arrayRow in _arrayTreatRows) {
				GridRow gridRow=new GridRow();
				gridRow.Cells.Add("");
				gridRow.Cells.Add("");
				gridRow.Cells.Add("");
				gridRow.Cells.Add(arrayRow[1]);
				gridRow.Cells.Add("");
				gridRow.Cells.Add(arrayRow[0]);
				gridRow.Cells.Add("");
				gridRow.Cells.Add(arrayRow[2]+(isBefore ? "" : GetTreatReason(arrayRow[6]).Suffix));
				gridRow.Cells.Add(arrayRow[3]);
				gridRow.Cells.Add(arrayRow[3]);
				gridRow.Cells.Add(arrayRow[4]);
				gridRow.Cells.Add("0.00");
				gridRow.Cells.Add("");
				gridRow.Cells.Add("0.00");
				gridRow.Cells.Add(arrayRow[5]);
				gridMain.ListGridRows.Add(gridRow);
			}
			gridMain.EndUpdate();
		}
		#endregion 1.5 The Treatment Plan row

		#region 1.6 The Appointments module, and the tooltip
		///<summary>Opt-in (OPMS_PAYERFREQ_GALLERY names the folder): an appointment of the Appointments module with the view's InsToSend[!] and
		///VerifyIns[V] corner marks and, after, the "$" or "?" mark beside them and the bubble's line, drawn by the panel's own methods (DrawElement,
		///DrawPayerHistoryMark, DrawBubblePayerHistory), at 100% and 150%; and the Treatment Plan row's tooltip. Files appt-<owes|check>-<before|after>-
		///<100|150>.png and tp-tooltip-<100|150>.png.</summary>
		[TestMethod]
		public void Gallery_PayerFreqPictures() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the PAYER-FREQ pictures.");
			}
			Directory.CreateDirectory(folder!);
			foreach(float scale in new[] { 1f,1.5f }) {
				string suffix=scale==1f ? "100" : "150";
				foreach(string kind in new[] { "owes","check" }) {
					foreach(bool isAfter in new[] { false,true }) {
						DrawAppt(Path.Combine(folder!,"appt-"+kind+"-"+(isAfter ? "after" : "before")+"-"+suffix+".png"),kind,isAfter,scale);
					}
				}
				DrawToolTip(Path.Combine(folder!,"tp-tooltip-"+suffix+".png"),"Prophylaxis - adult"+GetTreatReason("program").Suffix,
					GetTreatReason("program").ToolTip,scale);
				DrawToolTip(Path.Combine(folder!,"tp-tooltip-api-"+suffix+".png"),"Intraoral - complete series"+GetTreatReason("api").Suffix,
					GetTreatReason("api").ToolTip,scale);
			}
		}

		///<summary>The check behind each appointment (fictional): the patient owes $508.00 for a cleaning over its limit, or a bitewing to check by hand.
		///</summary>
		public static WorkflowFrequencyCheck MakeApptCheck(string kind) {
			if(kind=="owes") {
				return new WorkflowFrequencyCheck { AptNum=77,PatNum=5,State=PayerHistoryClient.StateRead,PatientOwes=508m,Lines=new List<WorkflowFrequencyLine> {
					new WorkflowFrequencyLine { ProcCode="D1110",Over=true,How="Estimate",
						Limit=new WorkflowFrequencyLimit { Quantity=2,Period="Years",Periods=1,Per="Patient",Held=true },
						Services=new List<WorkflowFrequencyService> { new WorkflowFrequencyService { Date=new DateOnly(2026,1,12) },
							new WorkflowFrequencyService { Date=new DateOnly(2026,6,15) } } } } };
			}
			return new WorkflowFrequencyCheck { AptNum=78,PatNum=6,State=PayerHistoryClient.StateRead,PatientOwes=0m,Lines=new List<WorkflowFrequencyLine> {
				new WorkflowFrequencyLine { ProcCode="D0274",Over=false,How="Check",CheckReason="NoTooth" } } };
		}

		private static void DrawAppt(string path,string kind,bool isAfter,float scale) {
			using ControlApptPanel controlApptPanel=new ControlApptPanel();
			using Font font=new Font(FontFamily.GenericSansSerif,8f*scale);
			SetField(controlApptPanel,"_font",font);
			SetField(controlApptPanel,"_heightLine",12f*scale);
			WorkflowFrequencyCheck workflowFrequencyCheck=MakeApptCheck(kind);
			if(isAfter) {
				SetField(controlApptPanel,"_payerHistoryView",new PayerHistoryView(new Dictionary<long,WorkflowFrequencyCheck> { { workflowFrequencyCheck.AptNum,workflowFrequencyCheck } },false));
				SetField(controlApptPanel,"_isPayerHistoryShown",true);
			}
			using DataTable table=new DataTable();
			foreach(string column in new[] { "AptNum","PatNum","AptStatus","insToSend[!]","verifyIns[V]" }) {
				table.Columns.Add(column);
			}
			DataRow dataRow=table.Rows.Add(workflowFrequencyCheck.AptNum.ToString(CultureInfo.InvariantCulture),workflowFrequencyCheck.PatNum.ToString(CultureInfo.InvariantCulture),
				((int)ApptStatus.Scheduled).ToString(CultureInfo.InvariantCulture),"!","V");
			List<ApptViewItem> listApptViewItems=new List<ApptViewItem> {
				new ApptViewItem { ElementDesc=EnumApptViewElement.InsToSend_excl.GetDescription(),ElementAlignment=ApptViewAlignment.UR,ElementColor=Color.White },
				new ApptViewItem { ElementDesc=EnumApptViewElement.VerifyIns_V.GetDescription(),ElementAlignment=ApptViewAlignment.UR,ElementColor=Color.Black },
			};
			int width=(int)(240*scale);
			int heightAppt=(int)(64*scale);
			int heightBubble=(int)(48*scale);
			using Bitmap bitmap=new Bitmap(width,heightAppt+heightBubble+(int)(8*scale),PixelFormat.Format24bppRgb);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.White);
				using SolidBrush brushAppt=new SolidBrush(Color.FromArgb(255,230,240,255));
				g.FillRectangle(brushAppt,0,0,width-1,heightAppt-1);
				g.DrawRectangle(Pens.Black,0,0,width-1,heightAppt-1);
				g.DrawString(kind=="owes" ? "Example, Avery" : "Sample, Jordan",font,Brushes.Black,new PointF(4*scale,2*scale));
				g.DrawString(kind=="owes" ? "Pro, PerEx" : "PerEx, 4BWX",font,Brushes.Black,new PointF(4*scale,2*scale+12f*scale));
				MethodInfo methodInfoElement=typeof(ControlApptPanel).GetMethod("DrawElement",FLAGS)!;
				PointF pointDraw=new PointF(width-1,0);
				for(int i=0;i<listApptViewItems.Count;i++) {
					pointDraw=(PointF)methodInfoElement.Invoke(controlApptPanel,new object[] { g,i,pointDraw,ApptViewStackBehavior.Vertical,ApptViewAlignment.UR,
						dataRow,listApptViewItems,(float)width,(float)heightAppt })!;
				}
				typeof(ControlApptPanel).GetMethod("DrawPayerHistoryMark",FLAGS)?.Invoke(controlApptPanel,new object[] { g,pointDraw,dataRow,(float)width,(float)heightAppt });
				int yBubble=heightAppt+(int)(8*scale);
				using SolidBrush brushBubble=new SolidBrush(Color.FromArgb(255,250,190));
				g.FillRectangle(brushBubble,0,yBubble,width-1,heightBubble-1);
				g.DrawRectangle(Pens.Gray,0,yBubble,width-1,heightBubble-1);
				g.DrawString(kind=="owes" ? "Example, Avery" : "Sample, Jordan",font,Brushes.Black,new PointF(4*scale,yBubble+2*scale));
				typeof(ControlApptPanel).GetMethod("DrawBubblePayerHistory",FLAGS)?.Invoke(controlApptPanel,new object[] { g,font,dataRow,4f*scale,yBubble+15f*scale,width });
			}
			bitmap.Save(path,ImageFormat.Png);
		}

		///<summary>The description cell and its tooltip under it, in a box as Windows draws a tooltip.</summary>
		internal static void DrawToolTip(string path,string description,string toolTip,float scale) {
			using Font font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
			TextFormatFlags textFormatFlags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix;
			Size sizeCell=TextRenderer.MeasureText(description,font,new Size((int)(400*scale),0),textFormatFlags);
			Size sizeText=TextRenderer.MeasureText(toolTip,font,new Size((int)(400*scale),0),textFormatFlags);
			int padding=(int)Math.Round(4*scale);
			int width=Math.Max(sizeCell.Width,sizeText.Width+(int)(16*scale))+padding*2+(int)(20*scale);
			int heightCell=sizeCell.Height+padding*2;
			using Bitmap bitmap=new Bitmap(width,heightCell+sizeText.Height+padding*3+(int)(6*scale),PixelFormat.Format24bppRgb);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(UiTheme.GetColor(EnumUiColor.Surface));
				using Pen penGrid=new Pen(UiTheme.GetColor(EnumUiColor.StrokeStrong));
				g.DrawRectangle(penGrid,0,0,width-1,heightCell-1);
				TextRenderer.DrawText(g,description,font,new Rectangle(padding,padding,sizeCell.Width,sizeCell.Height),UiTheme.Text,textFormatFlags);
				Rectangle rectangleTip=new Rectangle((int)(16*scale),heightCell+(int)(4*scale),sizeText.Width+padding*2+2,sizeText.Height+padding*2+2);
				using SolidBrush brushTip=new SolidBrush(UiTheme.GetColor(EnumUiColor.SurfaceRaised));
				g.FillRectangle(brushTip,rectangleTip);
				g.DrawRectangle(penGrid,rectangleTip);
				TextRenderer.DrawText(g,toolTip,font,new Rectangle(rectangleTip.X+padding+1,rectangleTip.Y+padding+1,sizeText.Width,sizeText.Height),UiTheme.Text,textFormatFlags);
			}
			bitmap.Save(path,ImageFormat.Png);
		}

		private static void SetField(object target,string name,object? value) {
			FieldInfo fieldInfo=target.GetType().GetField(name,FLAGS) ?? throw new MissingFieldException(target.GetType().Name,name);
			fieldInfo.SetValue(target,value);
		}
		#endregion 1.6 The Appointments module, and the tooltip
	}
}
