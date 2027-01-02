// PARITY-WEB (docs/specs/parity-web.md, section 5): the history of a verification, from a row of the Insurance Verification List: who verified the coverage and its plan, when, with status and note; and what the server
// has read from the payer about the limits of the visit's procedures, where it reads that by itself. To look at only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Workflow;
using Task=System.Threading.Tasks.Task;

namespace OpenPmsDental {
	public partial class FormInsVerifyHistory:FormODBase {
		private readonly InsVerifyGridObject _insVerifyGridObject;

		public FormInsVerifyHistory(InsVerifyGridObject insVerifyGridObject) {
			InitializeComponent();
			InitializeLayoutManager();
			_insVerifyGridObject=insVerifyGridObject;
			Lan.F(this);
		}

		private async void FormInsVerifyHistory_Load(object? sender,EventArgs e) {
			InsVerify insVerify=_insVerifyGridObject.InsVerifyPat??_insVerifyGridObject.InsVerifyPlan;
			Text=Lan.g(this,"Verification History")+" - "+string.Join(", ",new[] { insVerify.PatientName,insVerify.CarrierName }.Where(x => !string.IsNullOrEmpty(x)));
			labelPayer.Text=Lan.g(this,"Loading...");
			long insVerifyNumPat=_insVerifyGridObject.InsVerifyPat?.InsVerifyNum??0;
			long insVerifyNumPlan=_insVerifyGridObject.InsVerifyPlan?.InsVerifyNum??0;
			string reason=GetReasonUnread(insVerify.AptNum);
			List<InsVerifyHist> listInsVerifyHists;
			WorkflowFrequencyCheck? workflowFrequencyCheck=null;
			try {
				listInsVerifyHists=await Task.Run(() => InsVerifyHists.GetForInsVerify(insVerifyNumPat).Concat(InsVerifyHists.GetForInsVerify(insVerifyNumPlan)).ToList());
				if(reason=="") {
					try {
						workflowFrequencyCheck=await Task.Run(() => new PayerHistoryClient(ApiConnection.GetSession).List(insVerify.AptNum));
						reason=workflowFrequencyCheck==null ? Lan.g(this,"Nothing was read from the payer for this visit.") : PayerHistoryClient.GetLine(workflowFrequencyCheck,CultureInfo.CurrentCulture,x => Lan.g(this,x));
					}
					catch(ApiException ex) {//the verifications show all the same
						reason=ex.Message;
					}
				}
			}
			catch(Exception ex) {//an async void handler lets nothing through
				ApiLog.Write("PARITY-WEB: the history of a verification was not read: "+(ex is ApiException apiException ? apiException.ToLogLine() : ex.GetType().Name));
				if(!IsDisposed) {
					MessageBox.Show(this,ex is ApiException ? ex.Message : Lan.g(this,"The history could not be read."));
					Close();
				}
				return;
			}
			if(IsDisposed) {
				return;//closed meanwhile
			}
			FillGridHistory(listInsVerifyHists.OrderByDescending(x => x.DateLastVerified).ThenByDescending(x => x.InsVerifyHistNum).ToList());
			FillPayer(workflowFrequencyCheck,reason);
		}

		private void FillGridHistory(List<InsVerifyHist> listInsVerifyHists) {
			gridMain.BeginUpdate();
			gridMain.Columns.Clear();
			gridMain.Columns.Add(new GridColumn(Lan.g("TableInsVerifyHistory","Verified"),70,GridSortingStrategy.DateParse));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableInsVerifyHistory","What"),130));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableInsVerifyHistory","By"),90));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableInsVerifyHistory","Assigned To"),90));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableInsVerifyHistory","Status"),110));
			gridMain.Columns.Add(new GridColumn(Lan.g("TableInsVerifyHistory","Note"),150) { IsWidthDynamic=true });
			gridMain.ListGridRows.Clear();
			foreach(InsVerifyHist insVerifyHist in listInsVerifyHists) {
				GridRow row=new GridRow();
				row.Cells.Add(insVerifyHist.DateLastVerified.Year<1880 ? "" : insVerifyHist.DateLastVerified.ToShortDateString());
				row.Cells.Add(Lan.g(this,insVerifyHist.VerifyType==VerifyTypes.PatientEnrollment ? "Patient Eligibility" : "Insurance Benefits"));
				row.Cells.Add(insVerifyHist.VerifyUserNum==0 ? "" : Userods.GetName(insVerifyHist.VerifyUserNum));
				row.Cells.Add(insVerifyHist.UserNum==0 ? "" : Userods.GetName(insVerifyHist.UserNum));
				row.Cells.Add(insVerifyHist.DefNum==0 ? "" : Defs.GetName(DefCat.InsuranceVerificationStatus,insVerifyHist.DefNum));
				row.Cells.Add(insVerifyHist.Note);
				gridMain.ListGridRows.Add(row);
			}
			gridMain.EndUpdate();
			if(listInsVerifyHists.Count==0) {
				gridMain.Title=Lan.g(this,"Verifications (none yet)");
			}
		}

		///<summary>Why the payer's limits for the row's visit are not asked for: without the server's feature or a visit. "": they are, and the server says it when this user may not.</summary>
		private string GetReasonUnread(long aptNum) {
			if(!PayerHistoryClient.IsServedKept()) {
				return Lan.g(this,"The server doesn't read from the payers by itself.");
			}
			return aptNum==0 ? Lan.g(this,"No visit to read for.") : "";
		}

		///<summary>The line says what was read, or why the grid is empty.</summary>
		private void FillPayer(WorkflowFrequencyCheck? workflowFrequencyCheck,string line) {
			labelPayer.Text=line;
			gridPayer.BeginUpdate();
			gridPayer.Columns.Clear();
			gridPayer.Columns.Add(new GridColumn(Lan.g("TableInsVerifyPayer","Procedure"),80));
			gridPayer.Columns.Add(new GridColumn(Lan.g("TableInsVerifyPayer","Tooth"),60));
			gridPayer.Columns.Add(new GridColumn(Lan.g("TableInsVerifyPayer","Limit Met"),70));
			gridPayer.Columns.Add(new GridColumn(Lan.g("TableInsVerifyPayer","Left"),50));
			gridPayer.Columns.Add(new GridColumn(Lan.g("TableInsVerifyPayer","Insurance Estimate"),115,HorizontalAlignment.Right));
			gridPayer.Columns.Add(new GridColumn(Lan.g("TableInsVerifyPayer","Patient Portion"),100,HorizontalAlignment.Right));
			gridPayer.Columns.Add(new GridColumn(Lan.g("TableInsVerifyPayer","Check by Hand"),150) { IsWidthDynamic=true });
			gridPayer.ListGridRows.Clear();
			foreach(WorkflowFrequencyLine workflowFrequencyLine in workflowFrequencyCheck?.Lines??new List<WorkflowFrequencyLine>()) {
				GridRow row=new GridRow();
				row.Cells.Add(workflowFrequencyLine.ProcCode);
				row.Cells.Add(workflowFrequencyLine.ToothNum??"");
				row.Cells.Add(workflowFrequencyLine.Over ? Lan.g(this,"Yes") : Lan.g(this,"No"));
				row.Cells.Add(workflowFrequencyLine.Remaining?.ToString()??"");
				row.Cells.Add(workflowFrequencyLine.InsEst?.ToString("C")??"");
				row.Cells.Add(workflowFrequencyLine.PatientPortion?.ToString("C")??"");
				row.Cells.Add(workflowFrequencyLine.CheckByHand==true ? (string.IsNullOrEmpty(workflowFrequencyLine.CheckReason) ? Lan.g(this,"Yes") : workflowFrequencyLine.CheckReason) : "");
				gridPayer.ListGridRows.Add(row);
			}
			gridPayer.EndUpdate();
		}
	}
}
