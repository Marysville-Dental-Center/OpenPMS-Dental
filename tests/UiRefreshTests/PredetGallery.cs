// The gallery of PREDET-2 and PREDET-3 (docs/specs/predetermination-decision.md, sections 2 to 5): the Treatment Plan module with the Predet column
// in each state (and the module before it), the Predeterminations setup window, Setup > Family / Insurance with its menu item, the appointment's
// PreAuth tag and bubble line, and Edit Appointment's notes about the expected answer and the lapse. FitGallery runs no Load and has no database,
// so the module and the setup window are filled here, only when OPMS_UI_PREDET_GALLERY_STATE is set; the menu, the tag and the notes are drawn by
// the opt-in test methods below (OPMS_PREDET_GALLERY names their folder). The before pictures are drawn by the same file on a copy of main, with
// the parts between the PREDET-AFTER markers taken out. F7 (section 8): the states "f7-before" and "f7-after" draw a declined option's procedures
// (before: "?" and ticked with their markers; after: "Declined 12/10"), and the hover texts include the declined option's. Fictional patients,
// codes and amounts only. Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
//PREDET-AFTER-START
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
//PREDET-AFTER-END

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the Treatment Plan module and the setup window (FitGallery, after its sample content), and the pictures
	///FitGallery does not draw.</summary>
	[TestClass]
	public class PredetGallery {
		public const string VARIABLE_STATE="OPMS_UI_PREDET_GALLERY_STATE";
		public const string VARIABLE_FOLDER="OPMS_PREDET_GALLERY";
		public const string WINDOW_TREAT="OpenPmsDental.ControlTreat";
		public const string WINDOW_SETUP="OpenPmsDental.FormPredeterminationSetup";
		public const string WINDOW_APPT="OpenPmsDental.FormApptEdit";
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
		private const BindingFlags FLAGS_STATIC=BindingFlags.Static|BindingFlags.NonPublic|BindingFlags.Public;

		///<summary>The module's rows: code, tooth, description, fee, primary insurance, patient, the Predet cell after, and whether the carrier wants
		///it preauthorized (the [PreAuth] marker before).</summary>
		private static readonly string[][] _arrayRows={
			new[] { "D0120","","Periodic evaluation","65.00","52.00","13.00","","" },
			new[] { "D2740","3","Crown, ceramic","1,250.00","625.00","625.00","?","needs" },
			new[] { "D2950","3","Core buildup","310.00","155.00","155.00","☑","onitsway" },
			new[] { "D6010","19","Implant body - endosteal","2,400.00","1,200.00","1,200.00","Sent 12/06","" },
			new[] { "D6058","19","Abutment supported crown","1,250.50","820.50","430.00","$820.50 / $430","" },
			new[] { "D4341","","Scaling and root planing, UR","260.00","208.00","52.00","☐","" },
			new[] { "D2750","14","Crown, PFM","1,200.00","600.00","600.00","Lapsed","" },
		};

		public static void Prepare(Control root,string window) {
			string state=Environment.GetEnvironmentVariable(VARIABLE_STATE)??"";
			if(window==WINDOW_TREAT && (state=="before" || state=="after" || state=="notshown")) {
				PrepareTreat(root,state);
				return;
			}
			if(window==WINDOW_TREAT && (state=="f7-before" || state=="f7-after")) {
				PrepareTreatDeclinedOption(root,state=="f7-after");
				return;
			}
			//PREDET-AFTER-START
			if(window==WINDOW_SETUP && (state=="shown" || state=="notshown" || state=="noapi")) {
				PrepareSetup(root,state);
			}
			if(window==WINDOW_APPT && (state=="appt-expected" || state=="appt-lapse")) {
				PrepareAppt(root,state);
			}
			//PREDET-AFTER-END
		}

		///<summary>The module's procedure grid with the default columns (Predet first after), seven fictional procedures of the patient's active plan;
		///"notshown" the API not answering. The cells' hover texts are Gallery_HoverTexts' pictures.</summary>
		private static void PrepareTreat(Control root,string state) {
			bool isAfter=state!="before";
			GridOD gridMain=(GridOD)Get(root,"gridMain");
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			if(isAfter) {
				gridMain.Columns.Add(new GridColumn("Predet",92,HorizontalAlignment.Center));
			}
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
			gridMain.Title="Procedures"+(state=="notshown" ? " (predeterminations not shown)" : "");
			foreach(string[] arrayRow in _arrayRows) {
				GridRow gridRow=new GridRow();
				if(isAfter) {
					GridCell gridCellPredet=new GridCell(state=="notshown" ? "—" : arrayRow[6]);
					if(state!="notshown" && arrayRow[6]=="?") {
						gridCellPredet.ColorText=UiTheme.Danger;
					}
					gridRow.Cells.Add(gridCellPredet);
				}
				gridRow.Cells.Add("");
				gridRow.Cells.Add("");
				gridRow.Cells.Add(arrayRow[1]);
				gridRow.Cells.Add("");
				gridRow.Cells.Add(arrayRow[0]);
				gridRow.Cells.Add("");
				GridCell gridCellDescript=new GridCell(arrayRow[2]);
				//Before: the carrier's [PreAuth] marker on the two it wants and has none for; after: the provider's decision says which.
				bool isOnItsWay=isAfter && state!="notshown" && arrayRow[7]=="onitsway";
				if(arrayRow[7]!="" && !isOnItsWay) {
					gridCellDescript.Text="[PreAuth] "+gridCellDescript.Text;
					gridCellDescript.ColorText=Color.Red;
				}
				if(isOnItsWay) {
					gridCellDescript.Text="[PreAuth on its way] "+gridCellDescript.Text;
					gridCellDescript.ColorText=UiTheme.TextSecondary;
				}
				gridRow.Cells.Add(gridCellDescript);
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

		///<summary>F7 (design section 8): the module on option A, the Inactive plan the patient declined on 12/10 by signing option B. Before, the
		///implant the provider ticked is "[PreAuth on its way]" and the abutment crown a "?" candidate with "[PreAuth]"; after, both show "Declined
		///12/10" (PredetLogic.GetCell from the states the program reads), read-only and without a marker. The extraction is no candidate: blank in
		///both. Fictional codes and amounts.</summary>
		private static void PrepareTreatDeclinedOption(Control root,bool isAfter) {
			string[][] arrayRows={
				new[] { "D6010","19","Implant body - endosteal","2,400.00","1,200.00","1,200.00","ticked" },
				new[] { "D6058","19","Abutment supported crown","1,250.00","625.00","625.00","candidate" },
				new[] { "D7140","19","Extraction, erupted tooth","180.00","144.00","36.00","" },
			};
			DateTime dateDeclined=new DateTime(2026,12,10,14,5,0);
			System.Globalization.CultureInfo culture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
			GridOD gridMain=(GridOD)Get(root,"gridMain");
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
			long procNum=21;
			foreach(string[] arrayRow in arrayRows) {
				GridRow gridRow=new GridRow();
				GridCell gridCellPredet=new GridCell("");
				GridCell gridCellDescript=new GridCell(arrayRow[2]);
				if(!isAfter && arrayRow[6]=="ticked") {
					gridCellPredet.Text="☑";
					gridCellDescript.Text="[PreAuth on its way] "+gridCellDescript.Text;
					gridCellDescript.ColorText=UiTheme.TextSecondary;
				}
				else if(!isAfter && arrayRow[6]=="candidate") {
					gridCellPredet.Text="?";
					gridCellPredet.ColorText=UiTheme.Danger;
					gridCellDescript.Text="[PreAuth] "+gridCellDescript.Text;
					gridCellDescript.ColorText=Color.Red;
				}
				//PREDET-AFTER-START
				else if(isAfter) {
					PredetRead predetRead=new PredetRead { PatNum=4 };
					if(arrayRow[6]=="ticked") {
						predetRead.Items.Add(new WorkflowPredetermination { PatNum=4,ProcNum=procNum,State=PredetLogic.STATE_WAITING,Decision=PredetLogic.DECISION_YES });
					}
					predetRead.DeclinedOnly[procNum]=dateDeclined;
					PredetCell predetCell=PredetLogic.GetCell(arrayRow[6]!="",predetRead.Find(procNum),culture,predetRead.GetDateDeclinedOnly(procNum));
					gridCellPredet.Text=predetCell.Text;
				}
				//PREDET-AFTER-END
				gridRow.Cells.Add(gridCellPredet);
				gridRow.Cells.Add("");
				gridRow.Cells.Add("");
				gridRow.Cells.Add(arrayRow[1]);
				gridRow.Cells.Add("");
				gridRow.Cells.Add(arrayRow[0]);
				gridRow.Cells.Add("");
				gridRow.Cells.Add(gridCellDescript);
				gridRow.Cells.Add(arrayRow[3]);
				gridRow.Cells.Add(arrayRow[3]);
				gridRow.Cells.Add(arrayRow[4]);
				gridRow.Cells.Add("0.00");
				gridRow.Cells.Add("");
				gridRow.Cells.Add("0.00");
				gridRow.Cells.Add(arrayRow[5]);
				gridMain.ListGridRows.Add(gridRow);
				procNum++;
			}
			gridMain.EndUpdate();
		}

		//PREDET-AFTER-START
		///<summary>The setup window as Load leaves it: "shown" the follow-up job's settings read (one task list chosen), "notshown" the API does not
		///answer, "noapi" this computer has no OpenPMS API address. Fictional codes and task lists.</summary>
		private static void PrepareSetup(Control root,string state) {
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			//The window is built without its constructor (WindowBuilder): its field initializers did not run.
			if(Get(form,"_listTaskListNums")==null) {
				Set(form,"_listTaskListNums",new List<long>());
			}
			((Control)Get(form,"textCodes")).Text="D2740-D2799, D6010-D6199";
			((Control)Get(form,"textQuiet")).Text="15";
			List<TaskList> listTaskLists=new List<TaskList> { new TaskList { TaskListNum=21,Descript="Front desk" },new TaskList { TaskListNum=22,Descript="Insurance" } };
			PredetFollowUpRead predetFollowUpRead=new PredetFollowUpRead { JobNum=5,ETag="\"j5\"" };
			if(state=="shown") {
				predetFollowUpRead.Settings.TaskListNum=22;
			}
			else if(state=="notshown") {
				predetFollowUpRead.NotShownMessage="The OpenPMS API at api.example.com did not answer, so the follow-up settings are not shown. The other "
					+"settings can still be saved.";
				listTaskLists.Clear();
			}
			else {
				predetFollowUpRead.NotShownMessage="This computer has no OpenPMS API address, so the follow-up settings the API keeps are not shown.";
				listTaskLists.Clear();
			}
			form.GetType().GetMethod("FillFollowUp",FLAGS)!.Invoke(form,new object[] { predetFollowUpRead,listTaskLists });
		}
		//PREDET-AFTER-END

		//PREDET-AFTER-START
		///<summary>PREDET-3: Edit Appointment's predetermination note, as the window shows it once the states are read: "appt-expected" a visit on
		///12/10 with a crown sent 12/06 and expected about 12/13, and a buildup answered; "appt-lapse" a visit on 7/1/2027 after the answered
		///estimate lapses (the warning first). Fictional codes and amounts.</summary>
		private static void PrepareAppt(Control root,string state) {
			Form? form=root as Form ?? root.FindForm();
			if(form==null) {
				return;
			}
			System.Globalization.CultureInfo culture=System.Globalization.CultureInfo.CurrentCulture;
			WorkflowPredetermination workflowPredeterminationSent=new WorkflowPredetermination { PatNum=4,ProcNum=11,State=PredetLogic.STATE_SENT,
				DateSent=new DateOnly(2026,12,6),DateExpected=new DateOnly(2026,12,13) };
			WorkflowPredetermination workflowPredeterminationAnswered=new WorkflowPredetermination { PatNum=4,ProcNum=12,State=PredetLogic.STATE_ANSWERED,
				PlanPays=155m,PatientPays=155m,DateLapses=new DateOnly(2027,6,12) };
			PredetApptNote predetApptNote=state=="appt-expected"
				? PredetApptNotes.GetNote(new DateTime(2026,12,10,9,0,0),new List<(string,WorkflowPredetermination?)> { ("D2740",workflowPredeterminationSent),
					("D2950",workflowPredeterminationAnswered) },culture)
				: PredetApptNotes.GetNote(new DateTime(2027,7,1,9,0,0),new List<(string,WorkflowPredetermination?)> { ("D2950",workflowPredeterminationAnswered) },
					culture);
			form.GetType().GetMethod("Predet_ShowNote",FLAGS)!.Invoke(form,new object[] { predetApptNote });
		}
		//PREDET-AFTER-END

		///<summary>Setup > Family / Insurance as the program builds it (LayoutSubMenuFamIns) on a computer with an OpenPMS API address, at 100% and
		///150%; on main (the before copy) the same menu without Predeterminations. Files menu-setup-famins-<100|150>.png.</summary>
		[TestMethod]
		public void Gallery_SetupFamIns_Predeterminations() {
			string folder=GetFolder();
			foreach(float scale in new[] { 1f,1.5f }) {
				object formOpenDental=System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(FormOpenDental));
				using MenuOD menuOD=new MenuOD();
				menuOD.LayoutManager=new LayoutManagerForms();
				menuOD.LayoutManager.SetScaleMS(scale);
				menuOD.Font=new Font(UiTheme.FONT_FAMILY_TODAY,8.25f*scale);
				menuOD.Size=new Size((int)(900*scale),(int)(24*scale));
				using Form form=new Form();
				form.Controls.Add(menuOD);
				menuOD.CreateControl();
				MenuItemOD menuItemFamIns=new MenuItemOD("Family / Insurance");
				menuOD.Add(menuItemFamIns);
				typeof(FormOpenDental).GetMethod("LayoutSubMenuFamIns",FLAGS)!.Invoke(formOpenDental,new object[] { menuItemFamIns });
				//RefreshMenuFrontDesk on a computer with an OpenPMS API address (the field is not on main).
				if(typeof(FormOpenDental).GetField("_menuItemPredeterminations",FLAGS)?.GetValue(formOpenDental) is MenuItemOD menuItemPredeterminations) {
					menuItemPredeterminations.Available=true;
				}
				menuOD.EndUpdate();
				menuOD.LayoutDropDown(menuItemFamIns);//laid out as its opening lays it out (PERF-FIX)
				ToolStripDropDown dropDown=menuItemFamIns.DropDown;
				dropDown.CreateControl();
				using Bitmap bitmap=new Bitmap(Math.Max(1,dropDown.Width),Math.Max(1,dropDown.Height),PixelFormat.Format24bppRgb);
				dropDown.DrawToBitmap(bitmap,new Rectangle(Point.Empty,bitmap.Size));
				bitmap.Save(Path.Combine(folder,"menu-setup-famins-"+(scale==1f ? "100" : "150")+".png"),ImageFormat.Png);
			}
		}

		///<summary>An appointment of the Appointments module with the PreAuthFlag element and its bubble line, drawn by the panel's own methods
		///(DrawElementPreAuthFlag, DrawBubblePreAuthFlag), at 100% and 150%: "needed" (no decision: as before), and after "onitsway" (the provider
		///ticked it). Files appt-preauth-<state>-<100|150>.png.</summary>
		[TestMethod]
		public void Gallery_ApptPreAuthTag() {
			string folder=GetFolder();
			List<string> listStates=new List<string> { "needed" };
			//PREDET-AFTER-START
			listStates.Add("onitsway");
			FieldInfo fieldInfoAddress=typeof(ApiConnection).GetField("_apiAddress",FLAGS_STATIC)!;
			FieldInfo fieldInfoRead=typeof(ApiConnection).GetField("_isAddressRead",FLAGS_STATIC)!;
			object? addressBefore=fieldInfoAddress.GetValue(null);
			object? isReadBefore=fieldInfoRead.GetValue(null);
			fieldInfoAddress.SetValue(null,ApiAddress.Parse("api.example.com:8443"));
			fieldInfoRead.SetValue(null,true);
			try {
			//PREDET-AFTER-END
				foreach(string state in listStates) {
					foreach(float scale in new[] { 1f,1.5f }) {
						DrawAppt(folder,state,scale);
					}
				}
			//PREDET-AFTER-START
			}
			finally {
				fieldInfoAddress.SetValue(null,addressBefore);
				fieldInfoRead.SetValue(null,isReadBefore);
			}
			//PREDET-AFTER-END
		}

		//PREDET-AFTER-START
		///<summary>The Predet cells' hover texts (PredetLogic.GetCell, as the module shows them in its tooltip), each in a box as Windows draws a
		///tooltip, at 100% and 150%: a candidate, ticked, ticked on a saved plan (read-only), sent, answered, lapsed, and the API not answering.
		///Files hover-<state>-<100|150>.png.</summary>
		[TestMethod]
		public void Gallery_HoverTexts() {
			string folder=GetFolder();
			System.Globalization.CultureInfo culture=System.Globalization.CultureInfo.GetCultureInfo("en-US");
			List<(string Name,string Text)> listHovers=new List<(string,string)> {
				("candidate",PredetLogic.GetCell(true,null,culture).ToolTip),
				("ticked",PredetLogic.GetCell(true,new WorkflowPredetermination { PatNum=4,ProcNum=12,State=PredetLogic.STATE_WAITING,Decision=PredetLogic.DECISION_YES },culture).ToolTip),
				("readonly",PredetLogic.MakeReadOnly(PredetLogic.GetCell(true,new WorkflowPredetermination { PatNum=4,ProcNum=12,State=PredetLogic.STATE_WAITING,Decision=PredetLogic.DECISION_YES },culture),
					"A saved treatment plan shows the decisions read-only.").ToolTip),
				("sent",PredetLogic.GetCell(true,new WorkflowPredetermination { PatNum=4,ProcNum=13,State=PredetLogic.STATE_SENT,DateSent=new DateOnly(2026,12,6),
					DateExpected=new DateOnly(2026,12,13) },culture).ToolTip),
				("answered",PredetLogic.GetCell(true,new WorkflowPredetermination { PatNum=4,ProcNum=14,State=PredetLogic.STATE_ANSWERED,PlanPays=820.5m,
					PatientPays=430m,DateAnswered=new DateOnly(2026,12,12),DateLapses=new DateOnly(2027,6,12),PayerNotes="Frequency: one crown per tooth in five years." },
					culture).ToolTip),
				("lapsed",PredetLogic.GetCell(true,new WorkflowPredetermination { PatNum=4,ProcNum=16,State=PredetLogic.STATE_LAPSED,DateLapses=new DateOnly(2026,11,30) },
					culture).ToolTip),
				//F7 (design section 8): only declined treatment options hold the procedure; a lapsed estimate there is not asked for again.
				("declinedoption",PredetLogic.GetCell(true,new WorkflowPredetermination { PatNum=4,ProcNum=21,State=PredetLogic.STATE_DECLINED_OPTION,
					Decision=PredetLogic.DECISION_YES },culture,new DateTime(2026,12,10,14,5,0)).ToolTip),
				("lapsed-declinedoption",PredetLogic.GetCell(true,new WorkflowPredetermination { PatNum=4,ProcNum=16,State=PredetLogic.STATE_LAPSED,
					DateLapses=new DateOnly(2026,11,30) },culture,new DateTime(2026,12,10,14,5,0)).ToolTip),
				("notshown",PredetLogic.GetUnavailableCell("The OpenPMS API at api.example.com did not answer, so the predeterminations are not shown.").ToolTip),
			};
			foreach((string Name,string Text) hover in listHovers) {
				foreach(float scale in new[] { 1f,1.5f }) {
					using Font font=new Font(UiTheme.FontBody.FontFamily,UiTheme.FontBody.Size*scale,UiTheme.FontBody.Style);
					TextFormatFlags textFormatFlags=TextFormatFlags.WordBreak|TextFormatFlags.NoPrefix;
					Size sizeText=TextRenderer.MeasureText(hover.Text,font,new Size((int)(400*scale),0),textFormatFlags);
					int padding=(int)Math.Round(4*scale);
					using Bitmap bitmap=new Bitmap(sizeText.Width+padding*2+2,sizeText.Height+padding*2+2,PixelFormat.Format24bppRgb);
					using(Graphics g=Graphics.FromImage(bitmap)) {
						g.Clear(UiTheme.GetColor(EnumUiColor.SurfaceRaised));
						using Pen pen=new Pen(UiTheme.GetColor(EnumUiColor.StrokeStrong));
						g.DrawRectangle(pen,0,0,bitmap.Width-1,bitmap.Height-1);
						TextRenderer.DrawText(g,hover.Text,font,new Rectangle(padding+1,padding+1,sizeText.Width,sizeText.Height),UiTheme.Text,textFormatFlags);
					}
					bitmap.Save(Path.Combine(folder,"hover-"+hover.Name+"-"+(scale==1f ? "100" : "150")+".png"),ImageFormat.Png);
				}
			}
		}
		//PREDET-AFTER-END

		private static void DrawAppt(string folder,string state,float scale) {
			using ControlApptPanel controlApptPanel=new ControlApptPanel();
			using Font font=new Font(FontFamily.GenericSansSerif,8f*scale);
			Set(controlApptPanel,"_font",font);
			Set(controlApptPanel,"_heightLine",12f*scale);
			//PREDET-AFTER-START
			if(state=="onitsway") {
				PredetStatesCache predetStatesCache=new PredetStatesCache(TimeProvider.System);
				predetStatesCache.Set(4,new PredetRead { PatNum=4,Items=new List<WorkflowPredetermination> {
					new WorkflowPredetermination { PatNum=4,ProcNum=12,State=PredetLogic.STATE_WAITING,Decision=PredetLogic.DECISION_YES } } });
				Set(controlApptPanel,"_predetStatesCache",predetStatesCache);
			}
			//PREDET-AFTER-END
			using DataTable table=new DataTable();
			foreach(string column in new[] { "PatNum",Appointments.PreAuthFlagColumn,Appointments.PreAuthCodesColumn,Appointments.PreAuthColorColumn,"preAuthProcs" }) {
				table.Columns.Add(column);
			}
			DataRow dataRow=table.Rows.Add("4","PreAuth","D2950","","12:D2950");
			ApptViewItem apptViewItem=new ApptViewItem { ElementColor=Color.Black };
			int width=(int)(240*scale);
			int heightAppt=(int)(64*scale);
			int heightBubble=(int)(40*scale);
			using Bitmap bitmap=new Bitmap(width,heightAppt+heightBubble+(int)(8*scale),PixelFormat.Format24bppRgb);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(Color.White);
				using SolidBrush brushAppt=new SolidBrush(Color.FromArgb(255,230,240,255));
				g.FillRectangle(brushAppt,0,0,width-1,heightAppt-1);
				g.DrawRectangle(Pens.Black,0,0,width-1,heightAppt-1);
				g.DrawString("Example, Avery",font,Brushes.Black,new PointF(4*scale,2*scale));
				g.DrawString("Buildup #3",font,Brushes.Black,new PointF(4*scale,2*scale+12f*scale));
				MethodInfo methodInfoElement=typeof(ControlApptPanel).GetMethod("DrawElementPreAuthFlag",FLAGS)!;
				methodInfoElement.Invoke(controlApptPanel,new object[] { g,new PointF(4*scale,2*scale+24f*scale),ApptViewStackBehavior.Vertical,ApptViewAlignment.Main,
					dataRow,apptViewItem,(float)width,(float)heightAppt,false });
				//The bubble's line under the appointment, in the bubble's colours.
				int yBubble=heightAppt+(int)(8*scale);
				using SolidBrush brushBubble=new SolidBrush(UiTheme.GetColor(EnumUiColor.SurfaceRaised));
				g.FillRectangle(brushBubble,0,yBubble,width-1,heightBubble-1);
				g.DrawRectangle(Pens.Gray,0,yBubble,width-1,heightBubble-1);
				MethodInfo methodInfoBubble=typeof(ControlApptPanel).GetMethod("DrawBubblePreAuthFlag",FLAGS)!;
				methodInfoBubble.Invoke(controlApptPanel,new object[] { g,font,dataRow,4f*scale,yBubble+4f*scale,width });
			}
			bitmap.Save(Path.Combine(folder,"appt-preauth-"+state+"-"+(scale==1f ? "100" : "150")+".png"),ImageFormat.Png);
		}

		private static string GetFolder() {
			string? folder=Environment.GetEnvironmentVariable(VARIABLE_FOLDER);
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: "+VARIABLE_FOLDER+" names the folder for the predetermination pictures.");
			}
			Directory.CreateDirectory(folder!);
			return folder!;
		}

		private static object Get(object target,string name) {
			for(Type? type=target.GetType();type!=null;type=type.BaseType) {
				FieldInfo? fieldInfo=type.GetField(name,FLAGS);
				if(fieldInfo!=null) {
					return fieldInfo.GetValue(target)!;
				}
			}
			throw new InvalidOperationException("No field "+name+" on "+target.GetType().Name);
		}

		private static void Set(object target,string name,object? value) {
			for(Type? type=target.GetType();type!=null;type=type.BaseType) {
				FieldInfo? fieldInfo=type.GetField(name,FLAGS);
				if(fieldInfo!=null) {
					fieldInfo.SetValue(target,value);
					return;
				}
			}
			throw new InvalidOperationException("No field "+name+" on "+target.GetType().Name);
		}
	}
}
