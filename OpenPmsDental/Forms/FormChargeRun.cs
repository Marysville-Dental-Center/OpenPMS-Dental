// MA-ROUTE-LEDGER (docs/specs/charges-not-finished.md): Charges Not Finished: a run of finance, billing or late charges, or an undo of them, that did not get to its end: how far it came, the patients
// whose charge is missing and why, and Go On or Undo. Billing/Finance Charges and Late Charges open it after such a run, and the Alerts window from its alert. It stays open beside the program, so
// that the accounts can be looked at one after the other. The words are ChargeRunText's.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Ledger;

namespace OpenPmsDental {
	public partial class FormChargeRun:FormODBase {
		private WorkflowBillingChargeRun _workflowBillingChargeRun;
		//What each button saves: pressed again after no answer it is the same request.
		private readonly object _savedGoOn=new object();
		private readonly object _savedUndo=new object();

		public FormChargeRun(WorkflowBillingChargeRun workflowBillingChargeRun) {
			_workflowBillingChargeRun=workflowBillingChargeRun;
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		public long RunNum => _workflowBillingChargeRun.RunNum;

		private void FormChargeRun_Load(object sender,EventArgs e) {
			ShowRun(_workflowBillingChargeRun);
		}

		private void ShowRun(WorkflowBillingChargeRun workflowBillingChargeRun) {
			Dictionary<long,string> dictNames=new Dictionary<long,string>();
			List<long> listPatNums=ChargeRunText.GetRows(workflowBillingChargeRun).Select(x => x.PatNum).Distinct().ToList();
			List<Patient> listPatients=new List<Patient>();
			if(ApiRouting.IsReadInThisBuild(ApiArea.Ledger)) {//READS-ACCOUNTPAY
				dictNames=ChargeRunText.GetNamesSkipped(workflowBillingChargeRun);
				listPatNums.RemoveAll(x => dictNames.ContainsKey(x));
				if(listPatNums.Count>0) {
					ApiListWindow.TryRead(this,() => listPatients=AccountChargeRuns.GetPatients(listPatNums));//without them the rows are still there
				}
			}
			else if(listPatNums.Count>0) {
				listPatients=AccountChargeRuns.GetPatients(listPatNums);
			}
			foreach(Patient patient in listPatients) {
				dictNames[patient.PatNum]=patient.GetNameLF();
			}
			Fill(workflowBillingChargeRun,dictNames);
		}

		private void Fill(WorkflowBillingChargeRun workflowBillingChargeRun,Dictionary<long,string> dictNames) {
			_workflowBillingChargeRun=workflowBillingChargeRun;
			labelWhat.Text=ChargeRunText.GetFirst(workflowBillingChargeRun);
			textHow.Text=string.Join("\n",ChargeRunText.GetLines(workflowBillingChargeRun)).Replace("\r\n","\n");//the box keeps its lines so
			butGoOn.Enabled=ChargeRunText.CanGoOn(workflowBillingChargeRun);
			butUndo.Text=ChargeRunText.IsUndo(workflowBillingChargeRun) ? Lan.g(this,"Undo Again") : Lan.g(this,"Undo");
			butUndo.Enabled=ChargeRunText.CanUndo(workflowBillingChargeRun);
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Patient"),200));
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Why"),400) { IsWidthDynamic=true });
			gridMain.Columns.Add(new GridColumn(Lan.g(gridMain.TranslationName,"Saved in Part"),90,HorizontalAlignment.Center));
			gridMain.ListGridRows.Clear();
			foreach(ChargeRunRow chargeRunRow in ChargeRunText.GetRows(workflowBillingChargeRun)) {
				GridRow row=new GridRow();
				row.Cells.Add(dictNames.TryGetValue(chargeRunRow.PatNum,out string? name) ? name : "");
				row.Cells.Add(chargeRunRow.Reason);
				row.Cells.Add(chargeRunRow.LedgerSaveNum>0 ? "X" : "");
				row.Tag=chargeRunRow;
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			if(gridMain.ListGridRows.Count>0) {
				gridMain.SetSelected(0,true);
			}
			SetEnabled();
		}

		private void SetEnabled() {
			ChargeRunRow? chargeRunRow=gridMain.SelectedTag<ChargeRunRow>();
			butGoToAccount.Enabled=chargeRunRow!=null;
			butOpenSave.Enabled=chargeRunRow?.LedgerSaveNum>0;
		}

		private void gridMain_SelectionCommitted(object sender,EventArgs e) {
			SetEnabled();
		}

		private void gridMain_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			GoToAccount();
		}

		private void butGoToAccount_Click(object sender,EventArgs e) {
			GoToAccount();
		}

		private void GoToAccount() {
			ChargeRunRow? chargeRunRow=gridMain.SelectedTag<ChargeRunRow>();
			if(chargeRunRow==null || !Security.IsAuthorized(EnumPermType.AccountModule)) {
				return;
			}
			GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:chargeRunRow.PatNum);
		}

		///<summary>What stopped part-way is finished or settled there; then Go On makes the rest.</summary>
		private void butOpenSave_Click(object sender,EventArgs e) {
			long ledgerSaveNum=gridMain.SelectedTag<ChargeRunRow>()?.LedgerSaveNum??0;
			if(ledgerSaveNum>0) {
				FormCardTransactions.ShowFor(0,0,ledgerSaveNum);
			}
		}

		private void butGoOn_Click(object sender,EventArgs e) {
			WorkflowBillingChargeRun workflowBillingChargeRun=_workflowBillingChargeRun;
			TakeResult(AccountChargeRunL.Run(this,Lan.g(this,"Making the charges that are missing")+"...",() => AccountChargeRuns.Continue(_savedGoOn,workflowBillingChargeRun)));
		}

		private void butUndo_Click(object sender,EventArgs e) {
			WorkflowBillingChargeRun workflowBillingChargeRun=_workflowBillingChargeRun;
			DateTime date=workflowBillingChargeRun.ChargeDate!.Value.ToDateTime(TimeOnly.MinValue);
			if(Security.IsGlobalDateLock(EnumPermType.AdjustmentEdit,date)) {
				return;
			}
			if(MessageBox.Show(this,ChargeRunText.GetUndoQuestion(workflowBillingChargeRun),"",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
				return;
			}
			TakeResult(AccountChargeRunL.Run(this,Lan.g(this,"Deleting the charges")+"...",() => ChargeRunText.IsLate(workflowBillingChargeRun) ? AccountChargeRuns.UndoLate(_savedUndo,date)
				: AccountChargeRuns.UndoFinance(_savedUndo,workflowBillingChargeRun.Kind!,date)));
		}

		///<summary>workflowBillingChargeRun: null when it was refused, which was shown.</summary>
		private void TakeResult(WorkflowBillingChargeRun? workflowBillingChargeRun) {
			if(workflowBillingChargeRun==null) {
				return;
			}
			Prefs.RefreshCache();//the API keeps the settings and the date of a run that got to its end
			ShowRun(workflowBillingChargeRun);
			if(ChargeRunText.StaysOpen(workflowBillingChargeRun)) {
				return;//it is shown
			}
			MessageBox.Show(this,ChargeRunText.GetFirst(workflowBillingChargeRun)+"\r\n\r\n"+string.Join("\r\n",ChargeRunText.GetLines(workflowBillingChargeRun)));
			Close();
		}

		private void butClose_Click(object sender,EventArgs e) {
			Close();
		}
	}
}
