using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Printing;
using System.Windows.Forms;
using OpenPmsDentalBusiness;

namespace OpenPmsDental{
	///<summary></summary>
	public class LabelSingle{
		//private PrintDocument pd;
		//private Patient Pat;
		//private Carrier CarrierCur;
		//private Referral ReferralCur;

		///<summary></summary>
		public LabelSingle(){
			
		}

		///<summary></summary>
		public static void PrintPat(long patNum) {
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabelPatientMail);
			if(PrefC.GetLong(PrefName.LabelPatientDefaultSheetDefNum)!=0) {//Try to use custom label sheet.
				try {
					sheetDef=SheetDefs.GetSheetDef(PrefC.GetLong(PrefName.LabelPatientDefaultSheetDefNum));
				}
				catch {//The default label could not be retrieved so just use the internal sheet.
				}
			}
			Sheet sheet=SheetUtil.CreateSheet(sheetDef);
			SheetParameter.SetParameter(sheet,"PatNum",patNum);
			if(!FormOpenL.TryFill(sheet)) {
				return;
			}
			try{
				SheetPrinting.Print(sheet);
			}
			catch(Exception ex){
				MessageBox.Show(ex.Message);
			}
		}

		public static void PrintCustomPatient(long patNum,SheetDef sheetDef) {
			SheetDefs.GetFieldsAndParameters(sheetDef);
			Sheet sheet=SheetUtil.CreateSheet(sheetDef);
			SheetParameter.SetParameter(sheet,"PatNum",patNum);
			if(!FormOpenL.TryFill(sheet)) {
				return;
			}
			try {
				SheetPrinting.Print(sheet);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
			}
		}

		public static void PrintPatientLFAddress(long patNum) {
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabelPatientLFAddress);
			Sheet sheet=SheetUtil.CreateSheet(sheetDef);
			SheetParameter.SetParameter(sheet,"PatNum",patNum);
			if(!FormOpenL.TryFill(sheet)) {
				return;
			}
			try {
				SheetPrinting.Print(sheet);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
			}
		}

		public static void PrintPatientLFChartNumber(long patNum) {
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabelPatientLFChartNumber);
			Sheet sheet=SheetUtil.CreateSheet(sheetDef);
			SheetParameter.SetParameter(sheet,"PatNum",patNum);
			if(!FormOpenL.TryFill(sheet)) {
				return;
			}
			try {
				SheetPrinting.Print(sheet);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
			}
		}

		public static void PrintPatientLFPatNum(long patNum) {
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabelPatientLFPatNum);
			Sheet sheet=SheetUtil.CreateSheet(sheetDef);
			SheetParameter.SetParameter(sheet,"PatNum",patNum);
			if(!FormOpenL.TryFill(sheet)) {
				return;
			}
			try {
				SheetPrinting.Print(sheet);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
			}
		}

		public static void PrintPatRadiograph(long patNum) {
			SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabelPatientRadiograph);
			Sheet sheet=SheetUtil.CreateSheet(sheetDef);
			SheetParameter.SetParameter(sheet,"PatNum",patNum);
			if(!FormOpenL.TryFill(sheet)) {
				return;
			}
			try {
				SheetPrinting.Print(sheet);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
			}
		}

		///<summary>A label for each text, one after the other, with one question for all of them when a text does not fit on its label. False when none was printed because of it.</summary>
		///<param name="listTexts">name: whose the label is.</param>
		///<param name="formsLeftOut">Null: why a label cannot be filled is shown at once.</param>
		public static bool PrintTexts(List<(string text,string name)> listTexts,FormsLeftOut formsLeftOut=null) {
			List<Sheet> listSheets=new List<Sheet>();
			foreach((string text,string name) in listTexts) {
				SheetDef sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabelText);
				Sheet sheet=SheetUtil.CreateSheet(sheetDef);
				SheetParameter.SetParameter(sheet,"PatNum",0L);
				sheet.Parameters.Add(new SheetParameter(false,"text"));
				SheetParameter.SetParameter(sheet,"text",text);
				if(FormOpenL.TryFill(sheet,formsLeftOut:formsLeftOut,name:name)) {
					listSheets.Add(sheet);
				}
			}
			if(!SheetTextCutL.MayPrint(listSheets)) {
				return false;
			}
			foreach(Sheet sheet in listSheets) {
				try {
					SheetPrinting.Print(sheet,isTextCutKnown:true);
				}
				catch(Exception ex) {
					MessageBox.Show(ex.Message);
				}
			}
			return true;
		}

		///<summary></summary>
		public static void PrintCarriers(List<long> carrierNums) {
			SheetDef sheetDef;
			List<SheetDef> customSheetDefs=SheetDefs.GetCustomForType(SheetTypeEnum.LabelCarrier);
			if(customSheetDefs.Count==0) {
				sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabelCarrier);
			}
			else {
				sheetDef=customSheetDefs[0];
				SheetDefs.GetFieldsAndParameters(sheetDef);
			}
			FormsLeftOut formsLeftOut=new FormsLeftOut();
			carrierNums.FindAll(x => x==0).ForEach(x => formsLeftOut.Add("",GetTextNoCarrier()));
			List<Sheet> sheetBatch=SheetUtil.CreateBatch(sheetDef,carrierNums.FindAll(x => x!=0),
				(sheet,carrierNum) => FormOpenL.TryFill(sheet,formsLeftOut:formsLeftOut,name:Carriers.GetName(carrierNum)));
			try{
				if(sheetBatch.Count>0) {
					SheetPrinting.PrintBatch(sheetBatch);
				}
			}
			catch(Exception ex){
				MessageBox.Show(ex.Message);
			}
			formsLeftOut.Show();
		}

		private static string GetTextNoCarrier() {
			return Lan.g("LabelSingle","There is no carrier to print a label for.");
		}

		///<summary></summary>
		///<param name="carrierNum">0, of a plan without a carrier or with one that no longer exists: says so and prints nothing.</param>
		public static void PrintCarrier(long carrierNum) {
			if(carrierNum==0) {
				SetupListsL.Tell(GetTextNoCarrier());
				return;
			}
			SheetDef sheetDef;
			List<SheetDef> customSheetDefs=SheetDefs.GetCustomForType(SheetTypeEnum.LabelCarrier);
			if(customSheetDefs.Count==0){
				sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabelCarrier);
			}
			else{
				sheetDef=customSheetDefs[0];
				SheetDefs.GetFieldsAndParameters(sheetDef);
			}
			Sheet sheet=SheetUtil.CreateSheet(sheetDef);
			SheetParameter.SetParameter(sheet,"CarrierNum",carrierNum);
			if(!FormOpenL.TryFill(sheet)) {
				return;
			}
			try {
				SheetPrinting.Print(sheet);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
			}
		}

		///<summary></summary>
		public static void PrintReferral(long referralNum) {
			SheetDef sheetDef;
			List<SheetDef> customSheetDefs=SheetDefs.GetCustomForType(SheetTypeEnum.LabelReferral);
			if(customSheetDefs.Count==0){
				sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabelReferral);
			}
			else{
				sheetDef=customSheetDefs[0];
				SheetDefs.GetFieldsAndParameters(sheetDef);
			}
			Sheet sheet=SheetUtil.CreateSheet(sheetDef);
			SheetParameter.SetParameter(sheet,"ReferralNum",referralNum);
			if(!FormOpenL.TryFill(sheet)) {
				return;
			}
			try {
				SheetPrinting.Print(sheet);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
			}
		}

		///<summary></summary>
		public static void PrintAppointment(long aptNum) {
			SheetDef sheetDef;
			List<SheetDef> customSheetDefs=SheetDefs.GetCustomForType(SheetTypeEnum.LabelAppointment);
			if(customSheetDefs.Count==0){
				sheetDef=SheetsInternal.GetSheetDef(SheetInternalType.LabelAppointment);
			}
			else{
				sheetDef=customSheetDefs[0];
				SheetDefs.GetFieldsAndParameters(sheetDef);
			}
			Sheet sheet=SheetUtil.CreateSheet(sheetDef);
			SheetParameter.SetParameter(sheet,"AptNum",aptNum);
			if(!FormOpenL.TryFill(sheet)) {
				return;
			}
			try {
				SheetPrinting.Print(sheet);
			}
			catch(Exception ex) {
				MessageBox.Show(ex.Message);
			}
		}

		

		

	}

}
