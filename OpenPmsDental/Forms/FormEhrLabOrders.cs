using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDental.UI;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormEhrLabOrders:FormODBase {
		public List<EhrLab> ListEhrLabs;
		public Patient PatCur;

		public FormEhrLabOrders() {
			InitializeComponent();
			InitializeLayoutManager();
		}

		private void FormEhrLabOrders_Load(object sender,EventArgs e) {
			FillGrid();
		}

		private void ShowOrders(List<EhrLabShown> listEhrLabsShown) {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			GridColumn col;
			col=new GridColumn("Date Time",80,HorizontalAlignment.Center);//Formatted yyyyMMdd
			col.SortingStrategy=GridSortingStrategy.DateParse;
			gridMain.Columns.Add(col);
			col=new GridColumn("Placer Order Number",130,HorizontalAlignment.Center);//Should be PK but might not be. Instead use Placer Order Num.
			gridMain.Columns.Add(col);
			col=new GridColumn("Filler Order Number",130,HorizontalAlignment.Center);//Should be PK but might not be. Instead use Placer Order Num.
			gridMain.Columns.Add(col);
			col=new GridColumn("Test Performed",430);//Should be PK but might not be. Instead use Placer Order Num.
			gridMain.Columns.Add(col);
			col=new GridColumn("Results In",80,HorizontalAlignment.Center);//Or date of latest result? or both?
			gridMain.Columns.Add(col);
			ListEhrLabs=listEhrLabsShown.ConvertAll(x => x.EhrLab);
			gridMain.ListGridRows.Clear();
			GridRow row;
			for(int i=0;i<ListEhrLabs.Count;i++) {
				row=new GridRow();
				string dateSt=ListEhrLabs[i].ResultDateTime.PadRight(8,'0').Substring(0,8);//stored in DB as yyyyMMddhhmmss-zzzz
				DateTime dateT=PIn.Date(dateSt.Substring(4,2)+"/"+dateSt.Substring(6,2)+"/"+dateSt.Substring(0,4));
				row.Cells.Add(dateT.ToShortDateString());//date only
				row.Cells.Add(ListEhrLabs[i].PlacerOrderNum);
				row.Cells.Add(ListEhrLabs[i].FillerOrderNum);
				row.Cells.Add(ListEhrLabs[i].UsiText);
				row.Cells.Add(listEhrLabsShown[i].CountResults.ToString());
				row.Tag=ListEhrLabs[i];
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
		}

		private void butImport_Click(object sender,EventArgs e) {
			using(Reads_BeginSaves()) {
				if(!Import()) {
					return;
				}
			}
			FillGrid();
		}

		///<summary>False when nothing was imported.</summary>
		private bool Import() {
			using MsgBoxCopyPaste MBCP = new MsgBoxCopyPaste("Paste HL7 Lab Message Text Here.");
			MBCP.textMain.SelectAll();
			MBCP.ShowDialog();
			if(MBCP.DialogResult!=DialogResult.OK) {
				return false;
			}
			List<EhrLab> listEhrLabs;
			try {
				listEhrLabs=EhrLabs.ProcessHl7Message(MBCP.textMain.Text);//Not a typical use of the msg box copy paste
				if(listEhrLabs[0].PatNum==PatCur.PatNum) {//only need to check the first lab.
					//nothing to do here. Imported lab matches the current patient.
				}
				else{//does not match current patient, redirect to import form which displays patient information and is build for importing.
					using FormEhrLabOrderImport FormLOI=new FormEhrLabOrderImport();
					FormLOI.PatCur=PatCur;
					FormLOI.Hl7LabMessage=MBCP.textMain.Text;
					FormLOI.ShowDialog();
					return true;
				}
				//else if(listEhrLabs[0].PatNum==0) {
				//	if(MessageBox.Show("Lab patient does not match current patient. Lab patient name is "
				//		+MBCP.textMain.Text.Split(new string[] { "\r\n" },StringSplitOptions.RemoveEmptyEntries)[1].Split('|')[5].Split('~')[0].Split('^')[1]+" "//first name
				//		+MBCP.textMain.Text.Split(new string[] { "\r\n" },StringSplitOptions.RemoveEmptyEntries)[1].Split('|')[5].Split('~')[0].Split('^')[1]+" "//last name
				//		+"\r\nWould you like to import lab for the current patient?","",MessageBoxButtons.OKCancel)!=DialogResult.OK) 
				//	{
				//		return;
				//	}
				//	//User agreed to import current lab(s) for current patient.
				//	for(int i=0;i<listEhrLabs.Count;i++) {
				//		listEhrLabs[i].PatNum=PatCur.PatNum;
				//		//TODO: Import external OIDs and PatIDs so that we can identify this patient next time.
				//	}
				//}
				//else {//Patnum is already associated with another patient.
				//	MessageBox.Show("This lab contains patient information for a different patient. Lab patient name is "
				//		+MBCP.textMain.Text.Split(new string[] { "\r\n" },StringSplitOptions.RemoveEmptyEntries)[1].Split('|')[5].Split('~')[0].Split('^')[1]+" "//first name
				//		+MBCP.textMain.Text.Split(new string[] { "\r\n" },StringSplitOptions.RemoveEmptyEntries)[1].Split('|')[5].Split('~')[0].Split('^')[1]);
				//	return;
				//}
			}
			catch (Exception Ex){
				MessageBox.Show(this,"Unable to import lab.\r\n"+Ex.Message);
				return false;
			}
			ImportLabs(listEhrLabs);
			return true;
		}

		private void ImportLabs(List<EhrLab> listEhrLabs) {
			for(int i=0;i<listEhrLabs.Count;i++) {
				//The order's results may be older than the stored ones, and are imported all the same: the order may be unchanged while its results are updated.
				//It would be better to check for updated results, unfortunately results have no unique identifiers.
				long patNumFrom=0;
				int countImagesLeft=-1;
				if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: the API knows whether the user orders as a provider
					EhrLab ehrLab=listEhrLabs[i];
					if(!ClinicalL.TrySave(() => LabSaves.SaveMessage(ehrLab,isEvenIfOlder:true,out patNumFrom,out countImagesLeft))) {
						break;
					}
				}
				else {
					Provider prov=Providers.GetProv(Security.CurUser.ProvNum);
					if(Security.CurUser.ProvNum!=0 && EhrProvKeys.GetKeysByFLName(prov.LName,prov.FName).Count>0) {//The user who is currently logged in is a provider and has a valid EHR key.
						listEhrLabs[i].IsCpoe=true;
					}
					patNumFrom=EhrLabs.GetStored(listEhrLabs[i])?.PatNum??0;
					listEhrLabs[i]=EhrLabs.SaveToDB(listEhrLabs[i]);//SAVE
				}
				FormEhrLabOrderImport.ShowMoved(listEhrLabs[i],patNumFrom,countImagesLeft);
				for(int j=0;j<listEhrLabs[i].ListEhrLabResults.Count;j++) {//EHR TRIGGER
					if(CDSPermissions.GetForUser(Security.CurUser.UserNum).ShowCDS && CDSPermissions.GetForUser(Security.CurUser.UserNum).LabTestCDS) {
						using FormCDSIntervention FormCDSI=new FormCDSIntervention();
						FormCDSI.ListCDSInterventions=EhrTriggers.TriggerMatch(listEhrLabs[i].ListEhrLabResults[j],PatCur);
						FormCDSI.ShowIfRequired();
					}
				}
			}
		}

		private void butAdd_Click(object sender,EventArgs e) {
			using(Reads_BeginSaves()) {
				if(!Add()) {
					return;
				}
			}
			FillGrid();
		}

		///<summary>False when the new order was cancelled.</summary>
		private bool Add() {
			using FormEhrLabOrderEdit2014 FormLOE=new FormEhrLabOrderEdit2014();
			FormLOE.EhrLabCur=new EhrLab();
			FormLOE.EhrLabCur.PatNum=PatCur.PatNum;
			FormLOE.IsNew=true;
			FormLOE.ShowDialog();
			if(FormLOE.DialogResult!=DialogResult.OK) {
				return false;
			}
			if(!ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: else the API counted the order with its save
				EhrMeasureEvent newMeasureEvent=new EhrMeasureEvent();
				newMeasureEvent.DateTEvent=DateTime.Now;
				newMeasureEvent.EventType=EhrMeasureEventType.CPOE_LabOrdered;//default
				Loinc loinc=Loincs.GetByCode(FormLOE.EhrLabCur.UsiID);
				if(loinc!=null && loinc.ClassType=="RAD") {//short circuit logic
					newMeasureEvent.EventType=EhrMeasureEventType.CPOE_RadOrdered;
				}
				newMeasureEvent.PatNum=FormLOE.EhrLabCur.PatNum;
				newMeasureEvent.MoreInfo="";
				newMeasureEvent.FKey=FormLOE.EhrLabCur.EhrLabNum;
				EhrMeasureEvents.Insert(newMeasureEvent);
				EhrLabs.SaveToDB(FormLOE.EhrLabCur);
			}
			for(int i=0;i<FormLOE.EhrLabCur.ListEhrLabResults.Count;i++) {
				if(CDSPermissions.GetForUser(Security.CurUser.UserNum).ShowCDS && CDSPermissions.GetForUser(Security.CurUser.UserNum).LabTestCDS) {
					using FormCDSIntervention FormCDSI=new FormCDSIntervention();
					FormCDSI.ListCDSInterventions=EhrTriggers.TriggerMatch(FormLOE.EhrLabCur.ListEhrLabResults[i],PatCur);
					FormCDSI.ShowIfRequired();
				}
			}
			return true;
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			using FormEhrLabOrderEdit2014 FormLOE=new FormEhrLabOrderEdit2014();
			FormLOE.EhrLabCur=ListEhrLabs[e.Row];
			using(Reads_BeginSaves()) {
				FormLOE.ShowDialog();
			}
			if(FormLOE.DialogResult!=DialogResult.OK) {
				return;
			}
			FillGrid();
			//TODO:maybe add more code here for when we come back from form... In case we delete a lab from the form.
		}

	}
}