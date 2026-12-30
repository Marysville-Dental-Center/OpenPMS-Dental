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
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.StatementsArea;

namespace OpenPmsDental {
	public partial class FormStatementOptions {
		///<summary>Set by the Billing List when it read StatementCur through the API (getStatementEdit). Null: the window reads it itself, or asks the database.</summary>
		public StatementEditAnswer? StatementEditAnswerCur;
		///<summary>Set by the Account when it is read through the API: the family of its patient, for a statement that is not stored yet.</summary>
		public Family? FamilyOfAccount;

		///<summary>With the statements read through the API nothing in this window asks the database, (docs/port-notes/READS-BILLING.md).</summary>
		private static bool IsReadThroughApi => ApiRouting.IsReadInThisBuild(ApiArea.Statements) && StatementRunL.IsApiWay();

		///<summary>What the API has beside the stored statement. It waits for the answer. Null, having said why, when there is none.</summary>
		private StatementEditAnswer? ReadStatementEdit() {
			if(StatementEditAnswerCur?.Statement.StatementNum==StatementCur.StatementNum && StatementEditAnswerCur.Statement.PatNum==StatementCur.PatNum) {
				return StatementEditAnswerCur;
			}
			try {
				StatementEditAnswerCur=BillingReads.GetStatementEdit(StatementCur.StatementNum);
			}
			catch(ApiException ex) {
				Cursor=Cursors.Default;
				MessageBox.Show(this,ex.Message);
				return null;
			}
			if(StatementEditAnswerCur==null) {
				Cursor=Cursors.Default;
				MsgBox.Show(this,"The statement has been deleted");
			}
			return StatementEditAnswerCur;
		}

		///<summary>The guarantor and, null for none, who heads the super family.</summary>
		private (OpenPmsDentalBusiness.Patient patientGuarantor,OpenPmsDentalBusiness.Patient? patientSuperHead) GetHeads() {
			if(StatementEditAnswerCur!=null) {
				return (StatementEditAnswerCur.Guarantor??new OpenPmsDentalBusiness.Patient(),StatementEditAnswerCur.SuperHead);//a record that is gone heads nothing
			}
			if(IsReadThroughApi && StatementCur.StatementNum!=0) {
				StatementEditAnswer? statementEditAnswer=ReadStatementEdit();
				return (statementEditAnswer?.Guarantor??new OpenPmsDentalBusiness.Patient(),statementEditAnswer?.SuperHead);
			}
			if(IsReadThroughApi && FamilyOfAccount!=null) {
				return GetHeadsOfAccount(FamilyOfAccount);
			}
			OpenPmsDentalBusiness.Patient patientGuarantor=Patients.GetFamily(StatementCur.PatNum).ListPats[0];
			return (patientGuarantor,Patients.GetPat(patientGuarantor.SuperFamily));
		}

		///<summary>The guarantor comes first in the Account's family. Only the head of a super family who is not in it is read.</summary>
		private (OpenPmsDentalBusiness.Patient patientGuarantor,OpenPmsDentalBusiness.Patient? patientSuperHead) GetHeadsOfAccount(Family family) {
			OpenPmsDentalBusiness.Patient patientGuarantor=family.ListPats[0];
			if(patientGuarantor.SuperFamily==0) {
				return (patientGuarantor,null);
			}
			OpenPmsDentalBusiness.Patient? patientSuperHead=family.ListPats.FirstOrDefault(x => x.PatNum==patientGuarantor.SuperFamily);
			try {
				return (patientGuarantor,patientSuperHead??ApiRows.Get<OpenPmsDentalBusiness.Patient>(patientGuarantor.SuperFamily));
			}
			catch(ApiException ex) {
				MessageBox.Show(this,ex.Message);
				return (patientGuarantor,null);//the box for the super family stays off
			}
		}

		///<summary>The e-mail with the statement's document from the API attached. Its document is made already. True when it was sent.</summary>
		private bool CreateEmailMessageFromApi(string attachPath,string fileName) {
			OpenPmsDentalBusiness.Patient? patient=ReadStatementEdit()?.Patient;
			if(patient==null) {
				return false;
			}
			byte[]? pdf=GetPdfThroughApi(isFresh:false);
			if(pdf==null || !StoreAttachment(attachPath,fileName,pdf)) {
				return false;
			}
			return ShowEmailMessage(patient,attachPath,fileName);
		}

		///<summary>Puts a file into the folder of attachments. False when the upload was cancelled.</summary>
		private static bool StoreAttachment(string attachPath,string fileName,byte[] arrayBytes) {
			if(PrefC.AtoZfolderUsed==DataStorageType.LocalAtoZ) {
				System.IO.File.WriteAllBytes(CodeBase.ODFileUtils.CombinePaths(attachPath,fileName),arrayBytes);
				return true;
			}
			UI.ProgressWin progressWin=new UI.ProgressWin();
			progressWin.StartingMessage="Uploading patient email...";
			progressWin.ActionMain=() => CloudStorage.Upload(attachPath,fileName,arrayBytes);
			progressWin.ShowDialog();
			return !progressWin.IsCancelled;
		}

		///<summary>The e-mail's text, by the statement as it was saved. Null, having said why, when there is no answer.</summary>
		private OpenPmsDentalBusiness.EmailMessage? ReadEmailMessage() {
			try {
				return BillingReads.GetEmail(StatementCur.StatementNum,checkExcludeTxfr.Checked);
			}
			catch(ApiException ex) {
				Cursor=Cursors.Default;
				MessageBox.Show(this,ex.Message);
				return null;
			}
		}

		///<summary>Export CSV: the file goes into the patient's images, with the rows of the document.</summary>
		private void ExportCsv() {
			if(IsReadThroughApi) {
				ExportCsvThroughApi();
			}
			else {
				Statements.SaveStatementAsCSV(StatementCur,checkExcludeTxfr.Checked);
			}
		}

		///<summary>The file that was filed. Null, having said why, when it could not be made or filed.</summary>
		private byte[]? ExportCsvThroughApi() {
			OpenPmsDentalBusiness.Patient? patient=ReadStatementEdit()?.Patient;//for the file's name
			if(patient==null) {
				return null;
			}
			try {
				return BillingReads.FileCsv(StatementCur,patient,checkExcludeTxfr.Checked);
			}
			catch(ApiException ex) {
				Cursor=Cursors.Default;
				MessageBox.Show(this,Lan.g(this,"The CSV file was not saved.")+"\r\n"+ex.Message);
				return null;
			}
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
