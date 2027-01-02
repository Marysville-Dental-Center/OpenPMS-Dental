// RX-ALLERGIES (docs/specs/rx-allergies.md): the box with the patient's allergies in the windows of a prescription, and the question before one is saved, printed or sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Clinical;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	///<summary>For one window and its patient. All methods are called on the window's thread.</summary>
	public sealed class RxAllergiesL {
		private readonly Form _form;
		private readonly System.Windows.Forms.TextBox? _textBox;
		private readonly long _patNum;
		private readonly RxAllergyQuestions _rxAllergyQuestions=new RxAllergyQuestions();
		private RxAllergies? _rxAllergies;
		private (string drug,List<string> listNamesInList)? _said;
		private (string drug,List<long> listRxAlertNums) _alertsSaid=("",new List<long>());

		///<summary>textBox: read only, several lines, with a scroll bar. Null: the window has none.</summary>
		public RxAllergiesL(Form form,System.Windows.Forms.TextBox? textBox,long patNum) {
			_form=form;
			_textBox=textBox;
			_patNum=patNum;
		}

		///<summary>Fills the box in the background, as the window opens.</summary>
		public async void Show() {
			try {
				Fill(Lan.g("RxAllergies","Loading..."),EnumUiColor.TextSecondary);
				long patNum=_patNum;
				RxAllergies rxAllergies=await Task.Run(() => RxAllergies.Read(patNum));
				if(_rxAllergies==null) {//else a button has read them meanwhile
					Take(rxAllergies);
				}
			}
			catch(Exception ex) when(!(ex is OutOfMemoryException)) {//an async void method lets nothing through
				ApiLog.Write("RX-ALLERGIES: the allergies were not read: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
				if(_rxAllergies==null) {
					Fill(Lan.g("RxAllergies","The allergies could not be read.")+(ex is ApiException ? "\r\n"+ex.Message : ""),EnumUiColor.Danger);
				}
			}
		}

		private void Take(RxAllergies rxAllergies) {
			_rxAllergies=rxAllergies;
			Fill(rxAllergies.GetText(),rxAllergies.ListAllergies.Count>0 ? EnumUiColor.Danger : EnumUiColor.Text);
		}

		private void Fill(string text,EnumUiColor enumUiColor) {
			if(_textBox==null || _textBox.IsDisposed) {
				return;
			}
			_textBox.Text=text;
			_textBox.BackColor=_textBox.BackColor;//Windows draws a read-only box in its own colour of text until the box has a colour of its own behind it
			_textBox.ForeColor=UiTheme.GetColor(enumUiColor);
		}

		///<summary>A rule of the practice's list has just named these allergies for the drug, and staff went on: they are not asked about again.</summary>
		public void SetSaid(string drug,List<string> listNamesInList,List<long> listRxAlertNums) {
			_said=(drug,listNamesInList);
			_alertsSaid=(drug,listRxAlertNums);
		}

		private void TakeSaid() {
			if(_said==null || _rxAllergies==null) {
				return;
			}
			_rxAllergyQuestions.SetSaid(_rxAllergies,_said.Value.drug,_said.Value.listNamesInList);
			_said=null;
		}

		private bool AskStaff(string question,string title) {
			return MessageBox.Show(_form,question,title,MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		///<summary>For a save or a print that the OpenPMS API itself compares with the allergies: it asks, and keeps the answer for every computer. Null with a server that doesn't: IsToPrescribe asks.</summary>
		public RxAllergyAsk? GetAsk(string drug) {
			if(!PrescriptionSaves.IsAllergyAsked()) {
				return null;
			}
			TakeSaid();//not read yet, or not readable: the API asks about those too
			List<long> listRxAlertNums=drug.Trim()==_alertsSaid.drug.Trim() ? _alertsSaid.listRxAlertNums : new List<long>();//said of that drug alone
			return new RxAllergyAsk(_rxAllergyQuestions.GetAnswered(drug),listRxAlertNums,x => AskStaff(x.Text,Lan.g("RxAllergies","Prescription")));//a rule of the list can have its own words
		}

		///<summary>Before the prescription is saved, printed or sent, when the server doesn't ask (GetAsk). rxCui: 0 when it is not known. False: it isn't, because staff said No, or because the allergies can't be read, which is said.</summary>
		public bool IsToPrescribe(string drug,long rxCui) {
			if(_rxAllergies==null) {
				RxAllergies? rxAllergies=null;
				long patNum=_patNum;
				if(!ApiListWindow.TryRead(_form,() => rxAllergies=Task.Run(() => RxAllergies.Read(patNum)).GetAwaiter().GetResult()) || rxAllergies==null) {//on the progress window's own thread
					MessageBox.Show(_form,Lan.g("RxAllergies","The patient's allergies could not be read, so the prescription was neither saved nor printed. Please try again."));
					return false;
				}
				Take(rxAllergies);
			}
			TakeSaid();
			return _rxAllergyQuestions.Ask(_rxAllergies!,drug,RxAllergies.GetTermsOfDrug(drug,rxCui,Medications.GetWhere(x => true)),x => AskStaff(x,Lan.g("RxAllergies","Allergy")));
		}
	}
}
