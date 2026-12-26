using System;
using System.Collections.Generic;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.Clinical;

namespace OpenPmsDental {
	public partial class FormEhrMedicalOrderRadEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		public MedicalOrder MedOrderCur;
		public bool IsNew;
		private List<Provider> _listProviders;

		public FormEhrMedicalOrderRadEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<MedicalOrder>(textDescription,nameof(MedicalOrder.Description));
		}

		private void FormMedicalOrderRadEdit_Load(object sender,EventArgs e) {
			textDateTime.Text=MedOrderCur.DateTimeOrder.Year<1880 ? "" : MedOrderCur.DateTimeOrder.ToString();
			checkIsDiscontinued.Checked=MedOrderCur.IsDiscontinued;
			_listProviders=Providers.GetDeepCopy(true);
			for(int i=0;i<_listProviders.Count;i++) {
				comboProv.Items.Add(_listProviders[i].GetLongDesc());
				if(MedOrderCur.ProvNum==_listProviders[i].ProvNum) {
					comboProv.SelectedIndex=i;
				}
			}
			//if a provider was subsequently hidden, the combobox may now be -1.
			textDescription.Text=MedOrderCur.Description;
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsNew) {
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(MessageBox.Show("Delete?","Delete?",MessageBoxButtons.OKCancel)==DialogResult.Cancel) {
				return;
			}
			try {
				MedicalOrders.Delete(MedOrderCur.MedicalOrderNum);
			}
			catch (Exception ex){
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender,EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textDescription.Text=="") {
				MessageBox.Show(this,"Please enter a description.");
				return;
			} 
			DateTime dateTimeOrder=PIn.DateT(textDateTime.Text);
			bool isStoredWithoutDate=!IsNew && MedOrderCur.DateTimeOrder.Year<1880;
			if(dateTimeOrder.Year<1880 && (textDateTime.Text!="" || !isStoredWithoutDate)) {//empty, or no date
				MessageBox.Show(this,"Please enter a Date Time with format DD/MM/YYYY HH:mm AM/PM");
				return;
			}
			MedicalOrder medicalOrderOld=MedOrderCur.Copy();
			MedOrderCur.DateTimeOrder=dateTimeOrder;
			MedOrderCur.Description=textDescription.Text;
			MedOrderCur.IsDiscontinued=checkIsDiscontinued.Checked;
			if(comboProv.SelectedIndex==-1) {
				//don't make any changes to provnum.  0 is ok, but should never happen.  ProvNum might also be for a hidden prov.
			}
			else {
				MedOrderCur.ProvNum=_listProviders[comboProv.SelectedIndex].ProvNum;
			}
			if(ClinicalCalls.IsOn()) {//MA-ROUTE-CHART: a new order is counted (ehrmeasureevent) by the API
				if(ClinicalL.TrySave(() => HealthSaves.SaveRow(MedOrderCur,medicalOrderOld,IsNew),MedOrderCur,medicalOrderOld)) {
					DialogResult=DialogResult.OK;
				}
				return;
			}
			if(IsNew) {
				MedicalOrders.Insert(MedOrderCur);
				EhrMeasureEvent newMeasureEvent=new EhrMeasureEvent();
				newMeasureEvent.DateTEvent=DateTime.Now;
				newMeasureEvent.EventType=EhrMeasureEventType.CPOE_RadOrdered;
				newMeasureEvent.PatNum=MedOrderCur.PatNum;
				newMeasureEvent.MoreInfo="";
				newMeasureEvent.FKey=MedOrderCur.MedicalOrderNum;
				EhrMeasureEvents.Insert(newMeasureEvent);
			}
			else {
				MedicalOrders.Update(MedOrderCur);
			}
			
			DialogResult=DialogResult.OK;
		}

	}
}