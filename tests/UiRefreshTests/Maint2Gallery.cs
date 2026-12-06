// The gallery of MAINT-2 (docs/specs/routine-maintenance-2.md, section 8): the maintenance windows whose layout changed, as FitGallery draws
// them (before and after), and the new states with fictional data (after only): recording a check with a step picture, a failed Yes/No answer
// and the corrective actions; an item's checklist with pictures and a Yes/No field; a Yes/No field's failing answer; the history with the
// corrective actions; the Work Days window. FitGallery runs no Load and has no database, so the states are filled here, only when
// OPMS_UI_MAINT2_GALLERY_STATES=1: the windows' other pictures stay as they are. The step picture is a synthetic colour gradient drawn here.
// Nothing is shown; no database.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;

namespace UiRefreshTests {
	///<summary>The gallery's preparation of the maintenance windows (FitGallery, after its sample content).</summary>
	public static class Maint2Gallery {
		public const string VARIABLE_STATES="OPMS_UI_MAINT2_GALLERY_STATES";
		public const string WINDOW_RECORD="OpenPmsDental.FormMaintRecordEdit";
		public const string WINDOW_ITEM="OpenPmsDental.FormMaintItemEdit";
		public const string WINDOW_FIELD="OpenPmsDental.FormMaintFieldEdit";
		public const string WINDOW_HISTORY="OpenPmsDental.FormMaintHistory";
		public const string WINDOW_BOARD="OpenPmsDental.FormMaintBoard";
		public const string WINDOW_WORK_DAYS="OpenPmsDental.FormMaintWorkDays";
		///<summary>The windows whose layout MAINT-2 changed, and the new one.</summary>
		public static readonly string[] ArrayWindows={ WINDOW_BOARD,WINDOW_ITEM,WINDOW_FIELD,WINDOW_RECORD,WINDOW_HISTORY,WINDOW_WORK_DAYS };
		private const BindingFlags FLAGS=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;

		private static MaintItem GetItem() {
			return new MaintItem { MaintItemNum=1,ItemName="Ultrasonic cleaner foil test",
				Description="Run a foil strip in the cleaner for 20 seconds and compare its pattern with the reference picture.",
				ScheduleType=EnumMaintScheduleType.Interval,IntervalCount=1,IntervalUnit=EnumMaintIntervalUnit.Weeks,LeadDays=2 };
		}

		private static List<MaintStep> GetSteps() {
			return new List<MaintStep> {
				new MaintStep { ItemOrder=0,Description="Fill the tank and degas for five minutes",ImageFileName="" },
				new MaintStep { ItemOrder=1,Description="Hold a foil strip upright in the middle of the tank for 20 seconds",ImageFileName="" },
				new MaintStep { ItemOrder=2,Description="Compare the foil's pattern with the reference picture",ImageFileName="20261204-101500_foil-reference.png" },
				new MaintStep { ItemOrder=3,Description="Check the indicator colour against the gradient",ImageFileName="20261204-101500_indicator-gradient.png" },
			};
		}

		private static List<MaintField> GetFields() {
			return new List<MaintField> {
				new MaintField { MaintFieldNum=11,ItemOrder=0,FieldName="Even pattern across the foil",FieldType=EnumMaintFieldType.YesNo,
					FailingAnswer=EnumMaintFailingAnswer.No,Unit="",IsRequired=true },
				new MaintField { MaintFieldNum=12,ItemOrder=1,FieldName="Holes or tears in the foil",FieldType=EnumMaintFieldType.YesNo,
					FailingAnswer=EnumMaintFailingAnswer.None,Unit="",IsRequired=false },
				new MaintField { MaintFieldNum=13,ItemOrder=2,FieldName="Water temperature",FieldType=EnumMaintFieldType.Number,Unit="°C",
					HasMax=true,ValueMax=40,IsRequired=false },
			};
		}

		///<summary>A synthetic reference picture: an indicator's colour gradient from purple (pass) to yellow (fail) with three marks.</summary>
		public static Bitmap DrawGradient() {
			Bitmap bitmap=new Bitmap(480,330);
			using Graphics g=Graphics.FromImage(bitmap);
			g.Clear(Color.White);
			Rectangle rectangle=new Rectangle(20,60,440,150);
			using(LinearGradientBrush brush=new LinearGradientBrush(rectangle,Color.Purple,Color.Gold,LinearGradientMode.Horizontal)) {
				ColorBlend colorBlend=new ColorBlend {
					Colors=new[] { Color.FromArgb(110,40,150),Color.FromArgb(200,90,150),Color.FromArgb(230,170,80),Color.FromArgb(245,220,60) },
					Positions=new[] { 0f,0.4f,0.7f,1f },
				};
				brush.InterpolationColors=colorBlend;
				g.FillRectangle(brush,rectangle);
			}
			using Pen pen=new Pen(Color.Black,3);
			foreach(int x in new[] { 20+440*4/10,20+440*7/10 }) {
				g.DrawLine(pen,x,40,x,230);
			}
			using SolidBrush brushText=new SolidBrush(Color.Black);
			using Font font=new Font("Segoe UI",18f,FontStyle.Bold,GraphicsUnit.Pixel);
			g.DrawString("PASS",font,brushText,60,250);
			g.DrawString("CHECK",font,brushText,205,250);
			g.DrawString("FAIL",font,brushText,360,250);
			return bitmap;
		}

		private static void Set(object target,string field,object? value) {
			FieldInfo? fieldInfo=target.GetType().GetField(field,FLAGS);
			if(fieldInfo==null) {
				throw new InvalidOperationException(target.GetType().Name+" has no field "+field+".");
			}
			fieldInfo.SetValue(target,value);
		}

		private static object? Get(object target,string field) {
			FieldInfo? fieldInfo=target.GetType().GetField(field,FLAGS);
			if(fieldInfo==null) {
				throw new InvalidOperationException(target.GetType().Name+" has no field "+field+".");
			}
			return fieldInfo.GetValue(target);
		}

		private static void Call(object target,string method,params object?[] arrayArgs) {
			MethodInfo? methodInfo=target.GetType().GetMethod(method,FLAGS);
			if(methodInfo==null) {
				throw new InvalidOperationException(target.GetType().Name+" has no method "+method+".");
			}
			methodInfo.Invoke(target,arrayArgs);
		}

		public static void Prepare(Control root,string window) {
			if(Environment.GetEnvironmentVariable(VARIABLE_STATES)!="1" || !ArrayWindows.Contains(window)) {
				return;
			}
			Form form=root as Form ?? root.FindForm() ?? throw new InvalidOperationException(window+" has no form.");
			switch(window) {
				case WINDOW_RECORD:
					PrepareRecord(form);
					break;
				case WINDOW_ITEM:
					PrepareItem(form);
					break;
				case WINDOW_FIELD:
					Set(form,"_maintField",GetFields()[0]);
					Call(form,"FormMaintFieldEdit_Load",null,EventArgs.Empty);
					break;
				case WINDOW_HISTORY:
					PrepareHistory(form);
					break;
				case WINDOW_WORK_DAYS:
					string[] arrayDayNames=System.Globalization.CultureInfo.InvariantCulture.DateTimeFormat.AbbreviatedDayNames;
					string[] arrayNames={ "checkSun","checkMon","checkTue","checkWed","checkThu","checkFri","checkSat" };
					for(int i=0;i<7;i++) {
						OpenPmsDental.UI.CheckBox checkBox=(OpenPmsDental.UI.CheckBox)Get(form,arrayNames[i])!;
						checkBox.Text=arrayDayNames[i];
						checkBox.Checked=i>=1 && i<=5;
					}
					break;
			}
		}

		///<summary>Recording the foil test: the steps ticked up to the gradient's, which is selected with its picture shown; the even-pattern answer
		///No (its failing answer) flagged, so the corrective actions box is shown and filled.</summary>
		private static void PrepareRecord(Form form) {
			MaintItem maintItem=GetItem();
			List<MaintStep> listSteps=GetSteps();
			List<MaintField> listFields=GetFields();
			Set(form,"_maintItem",maintItem);
			Set(form,"_listMaintSteps",listSteps);
			Set(form,"_listStepsDone",new List<bool> { true,true,true,false });
			Set(form,"_listMaintFields",listFields);
			Set(form,"_listFieldValues",new List<string> { MaintValues.VALUE_FALSE,MaintValues.VALUE_FALSE,"" });
			((Control)Get(form,"labelItem")!).Text=maintItem.ItemName;
			((Control)Get(form,"textDescription")!).Text=maintItem.Description;
			((Control)Get(form,"labelDue")!).Text="Closes the due date 12/04/2026";
			((Control)Get(form,"textDateDone")!).Text="12/04/2026";
			((Control)Get(form,"labelDoneBy")!).Text="Done and recorded by synthassist";
			((Control)Get(form,"textCorrective")!).Text="Replaced the transducer gasket, degassed again and ran a new foil: even pattern.";
			Call(form,"FillGridSteps");
			Call(form,"FillGridFields");
			GridOD gridSteps=(GridOD)Get(form,"gridSteps")!;
			gridSteps.SetSelected(3,true);
			Set(form,"_indexStepPicture",3);
			PictureBox pictureStep=(PictureBox)Get(form,"pictureStep")!;
			Bitmap bitmap=DrawGradient();
			Set(form,"_bitmapStep",bitmap);
			pictureStep.Image=bitmap;
			pictureStep.Visible=true;
			((Control)Get(form,"labelPictureNone")!).Visible=false;
			((Control)Get(form,"butViewPicture")!).Enabled=true;
			Call(form,"SetCorrectiveControls");
		}

		///<summary>The foil test's setup: the steps with two pictures, the gradient's selected, and the Yes/No fields with their failing answers.</summary>
		private static void PrepareItem(Form form) {
			MaintItem maintItem=GetItem();
			Set(form,"_maintItem",maintItem);
			Set(form,"_listMaintSteps",GetSteps());
			Set(form,"_listMaintFields",GetFields());
			((Control)Get(form,"textName")!).Text=maintItem.ItemName;
			((Control)Get(form,"textDescription")!).Text=maintItem.Description;
			Call(form,"FillGridSteps");
			Call(form,"FillGridFields");
			((GridOD)Get(form,"gridSteps")!).SetSelected(3,true);
		}

		///<summary>The foil test's history: a failed check with its corrective actions after its results, selected, and two passes.</summary>
		private static void PrepareHistory(Form form) {
			List<MaintRecord> listRecords=new List<MaintRecord> {
				new MaintRecord { MaintRecordNum=3,MaintItemNum=1,DateDone=new DateTime(2026,12,4),DateDue=new DateTime(2026,12,4),IsFlagged=true,Note="",
					CorrectiveActions="Replaced the transducer gasket, degassed again and ran a new foil: even pattern.",SecDateTEntry=new DateTime(2026,12,4,9,12,0) },
				new MaintRecord { MaintRecordNum=2,MaintItemNum=1,DateDone=new DateTime(2026,11,27),DateDue=new DateTime(2026,11,27),Note="",CorrectiveActions="",
					SecDateTEntry=new DateTime(2026,11,27,8,55,0) },
				new MaintRecord { MaintRecordNum=1,MaintItemNum=1,DateDone=new DateTime(2026,11,20),DateDue=new DateTime(2026,11,20),Note="",CorrectiveActions="",
					SecDateTEntry=new DateTime(2026,11,20,9,3,0) },
			};
			List<MaintRecordValue> listValues=new List<MaintRecordValue>();
			foreach(MaintRecord maintRecord in listRecords) {
				List<MaintStep> listSteps=GetSteps();
				for(int i=0;i<listSteps.Count;i++) {
					listValues.Add(new MaintRecordValue { MaintRecordNum=maintRecord.MaintRecordNum,FieldType=EnumMaintFieldType.ChecklistStep,
						Label=(i+1)+". "+listSteps[i].Description,ValueText=MaintValues.VALUE_TRUE,Unit="" });
				}
				bool isFailed=maintRecord.IsFlagged;
				listValues.Add(new MaintRecordValue { MaintRecordNum=maintRecord.MaintRecordNum,FieldType=EnumMaintFieldType.YesNo,
					Label="Even pattern across the foil",ValueText=isFailed ? MaintValues.VALUE_FALSE : MaintValues.VALUE_TRUE,IsFlagged=isFailed,Unit="" });
				listValues.Add(new MaintRecordValue { MaintRecordNum=maintRecord.MaintRecordNum,FieldType=EnumMaintFieldType.YesNo,
					Label="Holes or tears in the foil",ValueText=MaintValues.VALUE_FALSE,Unit="" });
			}
			Set(form,"_maintItemNum",1L);
			Set(form,"_listMaintRecords",listRecords);
			Set(form,"_listMaintRecordValues",listValues);
			((Control)Get(form,"labelItem")!).Text="Ultrasonic cleaner foil test";
			((Control)Get(form,"textDateFrom")!).Text="12/04/2025";
			((Control)Get(form,"textDateTo")!).Text="12/04/2026";
			GridOD gridMain=(GridOD)Get(form,"gridMain")!;
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			foreach(GridColumn gridColumn in MaintHistoryGrid.GetColumns(gridMain.TranslationName,isAllItems:false)) {
				gridMain.Columns.Add(gridColumn);
			}
			gridMain.ListGridRows.Clear();
			foreach(MaintRecord maintRecord in listRecords) {
				//As FormMaintHistory.FillGrid makes a row, with a fictional user's name (the gallery has no database).
				List<MaintRecordValue> listValuesRecord=listValues.FindAll(x => x.MaintRecordNum==maintRecord.MaintRecordNum);
				GridRow row=new GridRow();
				row.Cells.Add(maintRecord.DateDone.ToShortDateString());
				row.Cells.Add("synthassist");
				row.Cells.Add(maintRecord.DateDue.ToShortDateString());
				row.Cells.Add("");
				row.Cells.Add(maintRecord.IsFlagged ? "X" : "");
				row.Cells.Add(MaintValues.GetChecklistText(listValuesRecord));
				row.Cells.Add(MaintValues.GetResultsText(listValuesRecord,maintRecord.CorrectiveActions));
				row.Cells.Add(maintRecord.Note);
				row.Cells.Add(MaintHistoryGrid.GetRecordedText(maintRecord.SecDateTEntry));
				row.Cells.Add("");
				if(maintRecord.IsFlagged) {
					row.ColorBackG=Color.FromArgb(255,215,215);
				}
				row.Tag=maintRecord;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			gridMain.SetSelected(0,true);
			Call(form,"FillGridValues");
		}
	}

	[TestClass]
	public class Maint2GalleryTests {
		///<summary>Opt-in: OPMS_UI_MAINT2_GALLERY names the folder of the MAINT-2 pictures. Draws the windows through FitGallery in the program's
		///font at 100% and 150%: as they are into after\windows-100 and after\windows-150 (the same run on the commit before gives the before
		///folders), and in the states above into after\states-100 and after\states-150 (New-UiGallery.ps1's -After; only after).</summary>
		[TestMethod]
		public void Gallery_Maint2_At100And150() {
			string? folder=Environment.GetEnvironmentVariable("OPMS_UI_MAINT2_GALLERY");
			if(string.IsNullOrEmpty(folder)) {
				Assert.Inconclusive("Opt-in: OPMS_UI_MAINT2_GALLERY names the folder for the MAINT-2 gallery pictures.");
			}
			string[] arrayVariables=new string[] { FitGallery.VARIABLE_FOLDER,FitGallery.VARIABLE_WINDOWS,FitGallery.VARIABLE_FONT,FitGallery.VARIABLE_SCALE,
				Maint2Gallery.VARIABLE_STATES };
			Dictionary<string,string?> dictBefore=arrayVariables.ToDictionary(x => x,x => Environment.GetEnvironmentVariable(x));
			try {
				foreach(string set in new[] { "windows","states" }) {
					foreach(string scale in new[] { "1","1.5" }) {
						string folderSet=Path.Combine(folder,"after",set+(scale=="1" ? "-100" : "-150"));
						Directory.CreateDirectory(folderSet);
						Environment.SetEnvironmentVariable(FitGallery.VARIABLE_FOLDER,folderSet);
						Environment.SetEnvironmentVariable(FitGallery.VARIABLE_WINDOWS,string.Join(",",Maint2Gallery.ArrayWindows));
						Environment.SetEnvironmentVariable(FitGallery.VARIABLE_FONT,"program");
						Environment.SetEnvironmentVariable(FitGallery.VARIABLE_SCALE,scale=="1" ? null : scale);
						Environment.SetEnvironmentVariable(Maint2Gallery.VARIABLE_STATES,set=="states" ? "1" : null);
						new FitGallery().Gallery_SliceWindows_InTheNewFont();
						string[] arrayFailed=File.ReadAllLines(Path.Combine(folderSet,"gallery-failed.txt"));
						Assert.AreEqual(0,arrayFailed.Length,folderSet+": "+string.Join("; ",arrayFailed));
					}
				}
			}
			finally {
				foreach(KeyValuePair<string,string?> pair in dictBefore) {
					Environment.SetEnvironmentVariable(pair.Key,pair.Value);
				}
			}
		}
	}
}
