// What the actions of the Images area do in windows: the program's WPF windows, and a sheet's answers and signatures.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Windows;
using System.Windows.Forms;
using OpenPmsDental;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using static ApiTrialTests.WindowParts;

namespace ApiTrialTests.Actions {
	public static class ImagesWindows {
		#region Windows of the FrmX kind
		///<summary>What to do in a window that opens, by its name; a WPF window is given itself, not the frame it is in.</summary>
		public static void OnFrm(TrialContext trialContext,string name,Action<object> action) {
			trialContext.Windows[name]=form => action(GetWindow(form));
		}

		///<summary>Types into a text box of a FrmX.</summary>
		public static void SetText(object frm,string control,string text) {
			Type(frm,control,text);
		}

		public static void SetTextOf(object textBox,string text) {
			textBox.GetType().GetProperty("Text")!.SetValue(textBox,text);
		}

		///<summary>Selects a row of a table or a list, in both kinds of window.</summary>
		public static void SelectRow(object window,string control,int row) {
			object grid=Get<object>(window,control);
			grid.GetType().GetMethod("SetSelected",new[] { typeof(int),typeof(bool) })!.Invoke(grid,new object[] { row,true });
		}

		///<summary>The first control of a kind inside another, as the program built it.</summary>
		public static T FindIn<T>(DependencyObject dependencyObject) where T:DependencyObject {
			return Below(dependencyObject).OfType<T>().First();
		}

		private static IEnumerable<DependencyObject> Below(DependencyObject dependencyObject) {
			foreach(DependencyObject child in LogicalTreeHelper.GetChildren(dependencyObject).OfType<DependencyObject>()) {
				yield return child;
				foreach(DependencyObject below in Below(child)) {
					yield return below;
				}
			}
		}
		#endregion Windows of the FrmX kind

		#region A sheet and its window
		///<summary>The answer of the sheet that NewSheet makes.</summary>
		public const string ANSWER="None that are known";

		public static SheetField Field(SheetFieldType sheetFieldType,string fieldName,string fieldValue,int y,int tabOrder=0) {
			return new SheetField { FieldType=sheetFieldType,FieldName=fieldName,FieldValue=fieldValue,XPos=20,YPos=y,Width=200,Height=40,FontName="Arial",FontSize=9,TabOrder=tabOrder,
				RadioButtonGroup="",RadioButtonValue="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="" };
		}

		///<summary>A sheet as it was filled in yesterday: an answer, a check box, a line drawn with the pen and two signature boxes, the first signed when isSigned.</summary>
		public static long NewSheet(long patNum,SheetTypeEnum sheetType=SheetTypeEnum.PatientForm,bool isSigned=false,string description="Consent",long sheetDefNum=0) {
			Sheet sheet=new Sheet { IsNew=true,PatNum=patNum,DateTimeSheet=DateTime.Today.AddDays(-1).AddHours(9),SheetType=sheetType,Description=description,FontName="Arial",FontSize=9,
				Width=850,Height=1100,InternalNote="",Parameters=new List<SheetParameter>(),SheetDefNum=sheetDefNum };
			long sheetNum=Sheets.Insert(sheet);
			foreach(SheetField sheetField in new[] { Field(SheetFieldType.InputField,"misc",ANSWER,20,tabOrder:1),Field(SheetFieldType.CheckBox,"misc","",80),
				Field(SheetFieldType.Drawing,"","300,300;310,310",0),Field(SheetFieldType.SigBox,"sig1","",500),Field(SheetFieldType.SigBox,"sig2","",600) })
			{
				sheetField.SheetNum=sheetNum;
				SheetFields.Insert(sheetField);
			}
			if(isSigned) {
				SignStored(sheetNum,"sig1");
			}
			return sheetNum;
		}

		///<summary>Signs a stored sheet, as another window would have.</summary>
		public static void SignStored(long sheetNum,string fieldName) {
			Sheet sheet=Sheets.GetSheet(sheetNum);
			SheetField sheetField=sheet.SheetFields.Single(x => x.FieldName==fieldName);
			using SignatureBox signatureBox=new SignatureBox();
			signatureBox.SetAutoKeyData(Sheets.GetSignatureKey(sheet));
			signatureBox.SetPointList(new List<PointF> { new PointF(5,5),new PointF(9,9) });
			sheetField.FieldValue="0"+signatureBox.GetSigString();
			sheetField.DateTimeSig=DateTime.Today.AddDays(-1).AddHours(9);
			SheetFields.Update(sheetField);
		}

		///<summary>Opens the sheet as it is stored, and does the action in its window.</summary>
		public static void InSheet(TrialContext trialContext,Action<Form> action,bool isInTerminal=false,string key="sheet") {
			trialContext.Windows[nameof(FormSheetFillEdit)]=action;
			using FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=Sheets.GetSheet(trialContext.Keys[key]),IsInTerminal=isInTerminal };
			trialContext.Say("Closed with",formSheetFillEdit.ShowDialog());
		}

		///<summary>The window with the sheet as it is stored now, for Read: it stays open, not shown, while somebody else changes the sheet.</summary>
		public static void OpenSheet(TrialContext trialContext,bool isInTerminal=false) {
			FormSheetFillEdit formSheetFillEdit=new FormSheetFillEdit { SheetCur=Sheets.GetSheet(trialContext.Keys["sheet"]),IsInTerminal=isInTerminal };
			formSheetFillEdit.CreateControl();
			_=formSheetFillEdit.Handle;
			Press(formSheetFillEdit,"FormSheetFillEdit_Load");
			trialContext.Kept["window"]=formSheetFillEdit;
		}

		///<summary>The action in the window that Read opened, which is closed afterwards.</summary>
		public static void InOpenSheet(TrialContext trialContext,Action<Form> action) {
			using Form form=(Form)trialContext.Kept["window"];
			action(form);
			trialContext.Say("Closed with",form.DialogResult);
		}

		///<summary>Clicks on the answer and types another.</summary>
		public static void Answer(Form form,string text,int y=20) {
			Click(form,30,y+10);
			//The window opened with a box on its first answer, and the click made one: what is typed is in every box that is left.
			foreach(ODtextBox textBox in Get<Control>(form,"panelMain").Controls.OfType<ODtextBox>().Where(x => (x.Tag as SheetField)?.YPos==y).ToList()) {
				textBox.Text=text;
				Press(form,"TextBox_LostFocus",textBox,EventArgs.Empty);
			}
		}

		///<summary>A click on the sheet, at the place of the layout.</summary>
		public static void Click(Form form,int x,int y) {
			Mouse(form,"panelMain_MouseDown",x,y);
			Mouse(form,"panelMain_MouseUp",x,y);
		}

		public static void Mouse(Form form,string method,int x,int y) {
			LayoutManagerForms layoutManagerForms=Get<LayoutManagerForms>(form,"LayoutManager");
			Press(form,method,Get<Control>(form,"panelMain"),new MouseEventArgs(MouseButtons.Left,1,layoutManagerForms.Scale(x),layoutManagerForms.Scale(y),0));
		}

		public static void Sign(Form form,string fieldName) {
			SignatureBoxWrapper signatureBoxWrapper=Get<List<SignatureBoxWrapper>>(form,"_listSignatureBoxWrappers").Single(x => ((SheetField)x.Tag!).FieldName==fieldName);
			if(!signatureBoxWrapper.Enabled || !signatureBoxWrapper.Parent!.Enabled) {
				throw new ControlIsOffException(fieldName+" is off in "+form.GetType().Name);
			}
			Sign(signatureBoxWrapper);
		}

		///<summary>Signs with the mouse, whose button is let go at the end.</summary>
		public static void Sign(SignatureBoxWrapper signatureBoxWrapper) {
			signatureBoxWrapper.ClearSignature();
			Get<SignatureBox>(signatureBoxWrapper,"signatureBox").SetPointList(new List<PointF> { new PointF(6,6),new PointF(8,8),new PointF(12,7),new PointF(0,0) });
		}

		///<summary>What staff would see of the signatures when the sheet is opened again.</summary>
		public static void SaySignatures(TrialContext trialContext,long sheetNum) {
			Sheet sheet=Sheets.GetSheet(sheetNum);
			foreach(SheetField sheetField in sheet.SheetFields.Where(x => x.FieldType==SheetFieldType.SigBox).OrderBy(x => x.FieldName)) {
				if(sheetField.FieldValue.Length<2) {
					trialContext.Say("The signature of "+sheetField.FieldName,"none");
					continue;
				}
				using SignatureBoxWrapper signatureBoxWrapper=new SignatureBoxWrapper();
				signatureBoxWrapper.FillSignature(false,Sheets.GetSignatureKey(sheet),sheetField.FieldValue.Substring(1));
				trialContext.Say("The signature of "+sheetField.FieldName,signatureBoxWrapper.IsValid && !signatureBoxWrapper.SigIsBlank ? "valid" : "invalid");
			}
		}
		#endregion A sheet and its window
	}
}
