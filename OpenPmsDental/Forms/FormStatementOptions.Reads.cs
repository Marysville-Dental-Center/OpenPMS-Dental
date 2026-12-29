// READS-RECALLS, section 5 (docs/port-notes/READS-RECALLS.md): the Statement window through the OpenPMS API: for one statement who heads the family and the super family comes with the statement; for many, one save
// writes what was chosen into each. Off in this build, where the database answers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.StatementsArea;

namespace OpenPmsDental {
	public partial class FormStatementOptions {
		///<summary>Set by the Billing List when it read StatementCur through the API (getStatementEdit). Null: the database is asked.</summary>
		public StatementEditAnswer? StatementEditAnswerCur;

		///<summary>The guarantor and, null for none, who heads the super family.</summary>
		private (OpenPmsDentalBusiness.Patient patientGuarantor,OpenPmsDentalBusiness.Patient? patientSuperHead) GetHeads() {
			if(StatementEditAnswerCur!=null) {
				return (StatementEditAnswerCur.Guarantor??new OpenPmsDentalBusiness.Patient(),StatementEditAnswerCur.SuperHead);//a record that is gone heads nothing
			}
			OpenPmsDentalBusiness.Patient patientGuarantor=Patients.GetFamily(StatementCur.PatNum).ListPats[0];
			return (patientGuarantor,Patients.GetPat(patientGuarantor.SuperFamily));
		}

		///<summary>What was chosen for all; what differs between the statements, and was left so, is not in it.</summary>
		private StatementsChange GetChanges(out List<string> listNullFields) {
			listNullFields=new List<string>();
			StatementsChange statementsChange=new StatementsChange { DateSent=textDate.Text=="" ? null : ToDate(textDate.Text),IsSent=GetChosen(checkIsSent),HidePayment=GetChosen(checkHidePayment),
				SinglePatient=GetChosen(checkSinglePatient),Intermingled=GetChosen(checkIntermingled),IsReceipt=GetChosen(checkIsReceipt),IsServiceDateView=GetChosen(checkServiceDateView),
				Mode=listMode.SelectedIndex==-1 ? null : listMode.GetSelected<OpenPmsDentalBusiness.StatementMode>().ToString(),Note=textNote.Text=="?" ? null : textNote.Text,
				NoteBold=textNoteBold.Text=="?" ? null : textNoteBold.Text };
			if(IsShowTransSinceZeroChanged()) {
				statementsChange.ShowTransSinceBalZero=checkBoxBillShowTransSinceZero.Checked;
				statementsChange.IsSinceBalZero=checkBoxBillShowTransSinceZero.Checked ? true : (bool?)null;
			}
			if(statementsChange.IsSinceBalZero==null && textDateStart.Text!="?") {
				statementsChange.DateRangeFrom=ToDate(textDateStart.Text);
				if(statementsChange.DateRangeFrom==null) {
					listNullFields.Add(nameof(StatementsChange.DateRangeFrom));
				}
			}
			if(textDateEnd.Text!="?") {
				statementsChange.DateRangeTo=ToDate(textDateEnd.Text);
				if(statementsChange.DateRangeTo==null) {
					listNullFields.Add(nameof(StatementsChange.DateRangeTo));
				}
			}
			return statementsChange;
		}

		private static bool? GetChosen(UI.CheckBox checkBox) {
			return checkBox.CheckState==CheckState.Indeterminate ? (bool?)null : checkBox.Checked;
		}

		///<summary>Null for blank.</summary>
		private static DateOnly? ToDate(string text) {
			DateTime date=PIn.Date(text);
			return date.Year<1880 ? (DateOnly?)null : DateOnly.FromDateTime(date);
		}

		///<summary>False, having said why, when the statements were not saved.</summary>
		private bool SaveManyThroughApi() {
			try {
				int countNotUpdated=BillingReads.UpdateMany(ListStatements.Select(x => x.StatementNum).ToList(),GetChanges(out List<string> listNullFields),listNullFields);
				if(countNotUpdated>0) {
					MessageBox.Show(this,Lan.g(this,"Statements that were not changed, as they are gone or cannot be changed this way:")+" "+countNotUpdated);
				}
				return true;
			}
			catch(ApiException ex) {
				Cursor=Cursors.Default;
				MessageBox.Show(this,ex.Message);
				return false;
			}
		}
	}
}
