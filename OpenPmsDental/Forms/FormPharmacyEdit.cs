using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness.Softphone;

namespace OpenPmsDental {
	/// <summary></summary>
	public partial class FormPharmacyEdit:FormODBase {
		private readonly TextLimits _textLimits=new TextLimits();//TEXT-LENGTHS
		///<summary>Current pharmacy that is being edited.</summary>
		public Pharmacy PharmacyCur;

		///<summary></summary>
		public FormPharmacyEdit() {
			InitializeComponent();
			InitializeLayoutManager();
			_textLimits.Set<Pharmacy>(textStoreName,nameof(Pharmacy.StoreName));
			_textLimits.Set<Pharmacy>(textPhone,nameof(Pharmacy.Phone));
			_textLimits.Set<Pharmacy>(textFax,nameof(Pharmacy.Fax));
			_textLimits.Set<Pharmacy>(textAddress,nameof(Pharmacy.Address));
			_textLimits.Set<Pharmacy>(textAddress2,nameof(Pharmacy.Address2));
			_textLimits.Set<Pharmacy>(textCity,nameof(Pharmacy.City));
			_textLimits.Set<Pharmacy>(textState,nameof(Pharmacy.State));
			_textLimits.Set<Pharmacy>(textZip,nameof(Pharmacy.Zip));
			_textLimits.Set<Pharmacy>(textNote,nameof(Pharmacy.Note));
			//CRM-3c (docs/specs/click-to-call.md): the call button in the pharmacy's phone field.
			ClickToCall.AddToField(textPhone,CallKind.Pharmacy);
			Lan.F(this);
		}

		private void FormPharmacyEdit_Load(object sender, System.EventArgs e) {
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA")) {//Canadian. en-CA or fr-CA
				label11.Text=Lang.g(this,"City, Province, Postal Code");
			}
			textStoreName.Text=PharmacyCur.StoreName;
			textPhone.Text=PharmacyCur.Phone;
			textFax.Text=PharmacyCur.Fax;
			textAddress.Text=PharmacyCur.Address;
			textAddress2.Text=PharmacyCur.Address2;
			textCity.Text=PharmacyCur.City;
			textState.Text=PharmacyCur.State;
			textZip.Text=PharmacyCur.Zip;
			textNote.Text=PharmacyCur.Note;
			//Selects all clinics that have a link to this pharmacy. This will only display and select the clinics the user has access to.
			List<PharmClinic> listPharmClinics=PharmClinics.GetPharmClinicsForPharmacy(PharmacyCur.PharmacyNum);
			comboClinic.ListClinicNumsSelected=listPharmClinics.Select(x => x.ClinicNum).ToList();
			//Save the currently selected clinics for synching down below.
			comboClinic.Tag=listPharmClinics.Where(x => comboClinic.ListClinicNumsSelected.Contains(x.ClinicNum)).ToList();
			//remember, this is NOT all PharmClinics for this Pharmacy, but only the ones that this user has permission to see
		}

		private void butDelete_Click(object sender, System.EventArgs e) {
			if(PharmacyCur.IsNew){
				DialogResult=DialogResult.Cancel;
				return;
			}
			if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Delete this Pharmacy?")) {
				return;
			}
			try{
				if(!SetupSaveL.TrySave(() => Pharmacies.DeleteObject(PharmacyCur.PharmacyNum))) {
					return;
				}
			}
			catch(Exception ex){
				MessageBox.Show(ex.Message);
				return;
			}
			DialogResult=DialogResult.OK;
		}

		private void butSave_Click(object sender, System.EventArgs e) {
			if(_textLimits.IsTooLong()) {
				return;
			}
			if(textStoreName.Text==""){
				MessageBox.Show(Lan.g(this,"Store name cannot be blank."));
				return;
			}
			if(CultureInfo.CurrentCulture.Name=="en-US"){
				if(textPhone.Text!="" && TelephoneNumbers.FormatNumbersExactTen(textPhone.Text)==""){
					MessageBox.Show(Lan.g(this,"Phone number must be in a 10-digit format."));
					return;
				}
				if(textFax.Text!="" && TelephoneNumbers.FormatNumbersExactTen(textFax.Text)==""){
					MessageBox.Show(Lan.g(this,"Fax number must be in a 10-digit format."));
					return;
				}
			}
			Pharmacy pharmacyOld=SetupListRefusal.CopyOf(PharmacyCur);//nothing changes it before here
			PharmacyCur.StoreName=textStoreName.Text;
			PharmacyCur.PharmID="";
			PharmacyCur.Phone=textPhone.Text;
			PharmacyCur.Fax=textFax.Text;
			PharmacyCur.Address=textAddress.Text;
			PharmacyCur.Address2=textAddress2.Text;
			PharmacyCur.City=textCity.Text;
			PharmacyCur.State=textState.Text;
			PharmacyCur.Zip=textZip.Text;
			PharmacyCur.Note=textNote.Text;
			//Update PharmClinic links
			List<PharmClinic> listPharmClinicOld=(List<PharmClinic>)comboClinic.Tag;
			//comboClinic.All might be selected, and would result in ListSelectedClinicNums containing only the clinics showing in the combobox, which very will not include clinics that user does not have permissions for.  "All" is not separately tested for.  Because the new list is synched against the old list, clinics that aren't showing are not affected one way or the other.
			bool isSaved=SetupSaveL.TrySave(() => Pharmacies.SaveWithClinics(PharmacyCur,PharmacyCur.IsNew ? null : pharmacyOld,comboClinic.ListClinicNumsSelected,
				listPharmClinicOld),PharmacyCur,pharmacyOld);
			if(!isSaved) {
				return;
			}
			DialogResult=DialogResult.OK;
		}

	}
}