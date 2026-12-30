// SP-STMT (docs/specs/scheduled-processes-api.md, section 4): the billing windows' statement runs through the OpenPMS API. Billing Options' Create
// List (createBillingStatements) and the Billing List's Send (sendStatements) start a run of the practice's Statements job; the program follows it
// with getStatementRun in a progress window (Cancel stops the run between statements: cancelWorkflowRun), then shows the results, saves the
// electronic statement files the run kept (getStatementRunFile) and prints the run's print batch (getStatementMailingDocument, then
// markStatementMailingPrinted once staff say every statement printed).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsDental {
	public static class StatementRunL {
		///<summary>How often the progress window asks the API how far the run is (the specification: every second or two).</summary>
		private static readonly TimeSpan _pollInterval=TimeSpan.FromSeconds(1.5);

		///<summary>Whether a window shows the OpenPMS API's way, without asking the server: always in the program; only a test that runs the old path
		///says otherwise (ApiRouting.FuncIsRoutedOverride).</summary>
		public static bool IsApiWay() {
			return ApiRouting.FuncIsRoutedOverride?.Invoke(ApiArea.Statements)??true;
		}

		///<summary>Whether the statements area goes through the OpenPMS API (always, in the program). False with the reason shown when the API cannot
		///be used: the statement or aging write is refused, never made directly instead. isRouted is false only when a test runs the old path.</summary>
		public static bool CanWrite(Form owner,out bool isRouted) {
			isRouted=false;
			try {
				isRouted=ApiRouting.IsRouted(ApiArea.Statements);
				return true;
			}
			catch(ApiException ex) {
				MessageBox.Show(owner,ex.Message);
				return false;
			}
		}

		///<summary>Brings the families' aging up to date after a change to their accounts (updateAccountAging for one, updateFamiliesAging for more),
		///as the windows did with Ledgers.ComputeAging. The change itself is saved already: a refusal is shown, never thrown, and the balances
		///catch up at the next aging. PERF-FIX (docs/specs/performance-fixes.md, 2.3): the aging runs on a background thread under the progress
		///window ("Updating the families' aging..."), so the window stays responsive; Cancel stops the waiting, not the aging.</summary>
		public static void UpdateAging(IWin32Window owner,List<long> listGuarantorNums) {
			List<long> listGuarantorNumsDistinct=listGuarantorNums.Where(x => x!=0).Distinct().ToList();
			if(listGuarantorNumsDistinct.Count==0) {
				return;
			}
			string message=AgingUpdate.Run(listGuarantorNumsDistinct,action => {
				ProgressWin progressWin=new ProgressWin();
				progressWin.StartingMessage=Lan.g("AgingRun","Updating the families' aging...");
				progressWin.ActionMain=action;//AgingUpdate.Run's action keeps its own refusal: nothing is thrown out of the window
				progressWin.ShowDialog();
			});
			if(message!="") {
				MessageBox.Show(owner,Lan.g("AgingRun","The account was saved, but its aging could not be updated now:")+"\r\n"+message);
			}
		}

		///<summary>How long Cancel waits for the run to have ended, so that what it did is shown.</summary>
		private const int CANCEL_WAIT_MS=4000;

		///<summary>Starts a run (funcStart: createBillingStatements or sendStatements) and follows it in a progress window over owner until it ends.
		///Returns the ended run, or null when nobody knows its end (the reason shown). A cancelled run is returned too, once it has ended: what it did stays done. After a Cancel that is not answered
		///yet the action goes on behind the closed window until the run is cancelled, also when the start itself was not answered yet.</summary>
		public static WorkflowStatementRun? StartAndWait(Form owner,Func<WorkflowStatementRun> funcStart,string startingText) {
			WorkflowStatementRun? workflowStatementRun=null;
			ApiException? apiExceptionCancel=null;
			bool isStarted=false;
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=startingText;
			progressWin.WorkerStopWaitMS=CANCEL_WAIT_MS;
			progressWin.ActionMain=() => {
				WorkflowStatementRun workflowStatementRunStarted=funcStart();
				isStarted=true;
				try {
					workflowStatementRun=ApiStatements.WaitForRun(workflowStatementRunStarted,
						x => ODEvent.Fire(ODEventType.ProgressBar,StatementRunText.GetProgressText(x)),_pollInterval,progressWin.CancellationToken);
				}
				catch(ApiException ex) when(progressWin.CancellationToken.IsCancellationRequested) {
					apiExceptionCancel=ex;
					throw;//the progress window logs what comes after a cancel
				}
			};
			try {
				progressWin.ShowDialog();
			}
			catch(ApiException ex) {
				MessageBox.Show(owner,StatementRunText.GetLostText(ex,isStarted));
				return null;
			}
			WorkflowStatementRun? workflowStatementRunEnded=workflowStatementRun;//after a cancel the action may still be at work
			if(workflowStatementRunEnded==null || !ApiStatements.IsRunEnded(workflowStatementRunEnded)) {
				MessageBox.Show(owner,StatementRunText.GetCancelledText(apiExceptionCancel));
				return null;
			}
			return workflowStatementRunEnded;
		}

		///<summary>The patients whose statements were not sent, by their numbers. It waits for the answer. Throws ApiException.</summary>
		public static Dictionary<long,string> GetNamesSkipped(WorkflowStatementRun workflowStatementRun) {
			return Patients.GetLimForPats(workflowStatementRun.Skipped.Select(x => x.PatNum).Where(x => x>0).Distinct().ToList()).ToDictionary(x => x.PatNum,x => Patients.GetNameLF(x));
		}

		///<summary>The Billing List's results after Send: the counts and skipped statements as the old results message said them, then the run's
		///electronic statement files to save and its print batch to print. funcGetMode: a statement's mode, for the words of a skip reason that depend
		///on it (ChannelUnavailable).</summary>
		public static void ShowSendResults(Form owner,WorkflowStatementRun workflowStatementRun,Func<long,StatementMode?>? funcGetMode=null) {
			string text="";
			if(!StatementRunText.IsDone(workflowStatementRun)) {
				text=StatementRunText.GetFailureText(workflowStatementRun)+"\r\n\r\n";
			}
			(int printed,int emailed,int sentElectronically)=StatementRunText.GetCounts(workflowStatementRun);
			text+=Lan.g("FormBilling","Printed:")+" "+printed+"\r\n"
				+Lan.g("FormBilling","Emailed:")+" "+emailed+"\r\n"
				+Lan.g("FormBilling","SentElect:")+" "+sentElectronically;
			//NAMES: a skipped patient by name, not by number; read for all of them at once
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			bool isRead=workflowStatementRun.Skipped.Count==0 || ApiListWindow.TryRead(owner,() => dictNames=GetNamesSkipped(workflowStatementRun));
			string skipped=StatementRunText.GetSkippedText(workflowStatementRun,patNum => dictNames.TryGetValue(patNum,out string? name) && name!="" ? name
				: isRead ? Lan.g("FormBilling","a deleted patient") : Lan.g("FormBilling","a patient whose name could not be read"),funcGetMode);
			if(skipped=="") {
				MessageBox.Show(owner,text);
			}
			else {
				text+="\r\n\r\n"+Lan.g("FormBilling","Would you like to see the skipped patients?");
				if(MessageBox.Show(owner,text,"",MessageBoxButtons.YesNo)==DialogResult.Yes) {
					using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(skipped);
					msgBoxCopyPaste.ShowDialog(owner);
				}
			}
			SaveRunFiles(owner,workflowStatementRun);
			if(workflowStatementRun.MailingNum is long mailingNum && printed>0) {
				PrintMailing(owner,mailingNum);
			}
		}

		///<summary>Saves the run's electronic statement files: into the vendor's output folder when it is set and exists, as before; else the user picks
		///each file (Cancel skips the rest, which the API keeps).</summary>
		public static void SaveRunFiles(Form owner,WorkflowStatementRun workflowStatementRun) {
			List<WorkflowStatementRunFilesItem> listFiles=workflowStatementRun.Files??new List<WorkflowStatementRunFilesItem>();
			if(listFiles.Count==0) {
				return;
			}
			string folder=StatementRunText.GetRunFileFolder(PrefC.GetEnum<BillingUseElectronicEnum>(PrefName.BillingUseElectronic),
				PrefC.GetString(PrefName.BillingElectStmtOutputPathPos),PrefC.GetString(PrefName.BillingElectStmtOutputPathEds),Directory.Exists,
				out string initialDirectory);
			foreach(WorkflowStatementRunFilesItem item in listFiles) {
				string fileName=Path.GetFileName(item.FileName);
				if(fileName=="" || fileName.IndexOfAny(Path.GetInvalidFileNameChars())>=0) {
					fileName="Statements.xml";//The API's name is not used as a path; a bad one is replaced.
				}
				string path;
				if(folder!="") {
					path=Path.Combine(folder,fileName);
				}
				else {
					using SaveFileDialog saveFileDialog=new SaveFileDialog();
					saveFileDialog.FileName=fileName;
					saveFileDialog.CheckPathExists=true;
					if(initialDirectory!="") {
						ODException.SwallowAnyException(() => Directory.CreateDirectory(initialDirectory));
						saveFileDialog.InitialDirectory=initialDirectory;
					}
					if(saveFileDialog.ShowDialog(owner)!=DialogResult.OK) {
						return;
					}
					path=saveFileDialog.FileName;
				}
				try {
					byte[] file=ApiStatements.GetRunFile(workflowStatementRun.RunNum,item.FileNum);
					File.WriteAllBytes(path,file);
				}
				catch(ApiException ex) {
					MessageBox.Show(owner,ex.Message);
					return;
				}
				catch(Exception ex) when(ex is IOException || ex is UnauthorizedAccessException) {
					Logger.WriteException(ex,"StatementRunL");
					MessageBox.Show(owner,Lan.g("StatementRun","The statement file could not be saved:")+" "+ex.Message);
					return;
				}
			}
		}

		///<summary>Prints a print batch: its PDF in the program's print preview, then, once Print was used, "Did every statement print?"; Yes marks the
		///batch printed, which marks its statements sent. Otherwise the batch waits in Print Batches. Returns true when marked printed.</summary>
		public static bool PrintMailing(Form owner,long mailingNum) {
			byte[] pdf=Array.Empty<byte>();
			ProgressWin progressWin=new ProgressWin();
			progressWin.StartingMessage=Lan.g("StatementRun","Getting the statements to print...");
			progressWin.ActionMain=() => {
				WorkflowStatementMailing workflowStatementMailing=ApiStatements.GetMailing(mailingNum);
				pdf=StatementMailingPdf.GetPrintDocument(workflowStatementMailing,StatementInserterBarcode.IsEnabled(),
					x => ApiStatements.GetMailingDocument(x),GetStatementPdf(mailingNum),GetLayout);
			};
			try {
				progressWin.ShowDialog();
			}
			catch(ApiException ex) {
				MessageBox.Show(owner,ex.Message);
				return false;
			}
			if(progressWin.IsCancelled || pdf.Length==0) {
				return false;
			}
			bool isPrinted;
			using(FormPdfPreview formPdfPreview=new FormPdfPreview()) {
				formPdfPreview.Pdf=pdf;
				formPdfPreview.Text=Lan.g("StatementRun","Statements to print");
				formPdfPreview.ShowDialog(owner);
				isPrinted=formPdfPreview.IsPrintClicked;
			}
			if(!isPrinted) {
				MessageBox.Show(owner,Lan.g("StatementRun","The statements wait in Print Batches until they are printed."));
				return false;
			}
			if(MessageBox.Show(owner,Lan.g("StatementRun","Did every statement print?"),"",MessageBoxButtons.YesNo)!=DialogResult.Yes) {
				MessageBox.Show(owner,Lan.g("StatementRun","The statements wait in Print Batches until they are printed."));
				return false;
			}
			try {
				ApiStatements.MarkMailingPrinted(mailingNum);
			}
			catch(ApiException ex) {
				MessageBox.Show(owner,ex.Message);
				return false;
			}
			return true;
		}

		private static Func<long,byte[]?> GetStatementPdf(long mailingNum) {
			return statementNum => {
				try {
					return ApiStatements.GetMailingDocument(mailingNum,new[] { statementNum });
				}
				catch(ApiException ex) when(ex.Status==404) {
					return null;//Deleted since the run.
				}
			};
		}

		///<summary>The statement's layout fields for the inserter barcode, or null (default spot) when they cannot be read.</summary>
		private static IEnumerable<SheetFieldDef>? GetLayout(long statementNum) {
			try {
				OpenPmsDentalBusiness.Statement? statement=ApiRouting.IsReadInThisBuild(ApiArea.Statements) ? ApiStatements.Get(statementNum) : Statements.GetStatement(statementNum);
				if(statement==null) {
					return null;
				}
				return SheetUtil.GetStatementSheetDef(statement)?.SheetFieldDefs;
			}
			catch(Exception ex) {
				Logger.WriteException(ex,"StatementRunL");
				return null;
			}
		}
	}
}
