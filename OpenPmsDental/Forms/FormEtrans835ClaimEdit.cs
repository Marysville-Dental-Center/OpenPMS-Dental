using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Printing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDentalBusiness;
using OpenPmsDental.UI;
using CodeBase;
using System.Linq;

namespace OpenPmsDental {
	public partial class FormEtrans835ClaimEdit:FormODBase {

		private X835 _x835;
		private Hx835_Claim _hx835_Claim;

		public FormEtrans835ClaimEdit(X835 x835,Hx835_Claim hx835_Claim) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_x835=x835;
			_hx835_Claim=hx835_Claim;
		}

		private void FormEtrans835ClaimEdit_Load(object sender,EventArgs e) {
			UI.NoticeStrip.Show(LayoutManager,gridProcedureBreakdown,"labelNotRead",EraNotRead.GetTextClaims(new List<Hx835_Claim> { _hx835_Claim }));
			FillAll();
		}

		private void FormEtrans835ClaimEdit_Resize(object sender,EventArgs e) {
			FillClaimAdjustments();//Because the grid columns change size depending on the form size.
			FillProcedureBreakdown();//Because the grid columns change size depending on the form size.
			FillAdjudicationInfo();//Because the grid columns change size depending on the form size.
			FillSupplementalInfo();//Because the grid columns change size depending on the form size.
		}

		private void FillAll() {
			FillClaimAdjustments();
			FillProcedureBreakdown();
			FillAdjudicationInfo();
			FillSupplementalInfo();
			FillHeader();
		}

		private void FillHeader() {
			Text="Claim Explanation of Benefits (EOB)";
			if(_hx835_Claim.Npi!="") {
				Text+=" - NPI: "+_hx835_Claim.Npi;
			}
			Text+=" - Patient: "+_hx835_Claim.PatientName.GetShown();
			textSubscriberName.Text=_hx835_Claim.SubscriberName.GetShown();
			textPatientName.Text=_hx835_Claim.PatientName.GetShown();
			textDateService.Text=EraShown.DatesService(_hx835_Claim);
			if(_hx835_Claim.DateServiceEnd>_hx835_Claim.DateServiceStart) {
				textDateService.Width=160;//Increase width to accout for extra text.
			}
			textClaimIdentifier.Text=_hx835_Claim.ClaimTrackingNumber;
			textPayorControlNum.Text=_hx835_Claim.PayerControlNumber;
			textStatus.Text=_hx835_Claim.StatusCodeDescript;
			textClaimFee.Text=EraShown.Amount(_hx835_Claim,EnumEraAmount.Fee);
			textClaimFee2.Text=EraShown.Amount(_hx835_Claim,EnumEraAmount.Fee);
			textInsPaid.Text=EraShown.Amount(_hx835_Claim,EnumEraAmount.InsPaid);
			textInsPaidCalc.Text=EraShown.InsPaidCalc(_hx835_Claim);
			textPatResp.Text=EraShown.Amount(_hx835_Claim,EnumEraAmount.PatientResp);
			if(_hx835_Claim.DatePayerReceived.Year>1880) {
				textDatePayerReceived.Text=_hx835_Claim.DatePayerReceived.ToShortDateString();
			}
		}

		private void FillClaimAdjustments() {
			if(_hx835_Claim.ListClaimAdjustments.Count==0) {
				gridClaimAdjustments.Title="EOB Claim Adjustments (None Reported)";
			}
			else {
				gridClaimAdjustments.Title="EOB Claim Adjustments";
			}
			gridClaimAdjustments.BeginUpdate();
			gridClaimAdjustments.Columns.Clear();
			const int colWidthReason=507;
			const int colWidthAdjAmt=62;
			//The size and order of the columns here mimics the EOB Claim Adjustments grid in FormEtrans835ClaimPay as close as possible.
			gridClaimAdjustments.Columns.Add(new UI.GridColumn("Reason",colWidthReason,HorizontalAlignment.Left));
			gridClaimAdjustments.Columns.Add(new UI.GridColumn("AdjAmt",colWidthAdjAmt,HorizontalAlignment.Right));
			gridClaimAdjustments.Columns.Add(new UI.GridColumn("Remarks",100,HorizontalAlignment.Left) { IsWidthDynamic=true });
			gridClaimAdjustments.ListGridRows.Clear();
			for(int i=0;i<_hx835_Claim.ListClaimAdjustments.Count;i++) {
				Hx835_Adj hx835_Adj=_hx835_Claim.ListClaimAdjustments[i];
				GridRow row=new GridRow();
				row.Tag=hx835_Adj;
				row.Cells.Add(new GridCell(hx835_Adj.ReasonDescript));//Reason
				row.Cells.Add(new GridCell(hx835_Adj.GetAmountShown()));//AdjAmt
				row.Cells.Add(new GridCell(hx835_Adj.AdjustRemarks));//Remarks
				gridClaimAdjustments.ListGridRows.Add(row);
			}
			gridClaimAdjustments.EndUpdate();
			textClaimAdjAmtSum.Text=EraShown.Sum(_hx835_Claim.ListClaimAdjustments);
		}

		private void FillProcedureBreakdown() {
			if(_hx835_Claim.ListProcs.Count==0) {
				gridProcedureBreakdown.Title="EOB Procedure Breakdown (None Reported)";
			}
			else {
				gridProcedureBreakdown.Title="EOB Procedure Breakdown";
			}
			gridProcedureBreakdown.BeginUpdate();
			gridProcedureBreakdown.Columns.Clear();
			gridProcedureBreakdown.Columns.Add(new GridColumn("Procedure",80,HorizontalAlignment.Left));
			gridProcedureBreakdown.Columns.Add(new GridColumn("ProcCode",80,HorizontalAlignment.Center));
			GridColumn col=new GridColumn("ProcDescript",80,HorizontalAlignment.Left);
			col.IsWidthDynamic=true;
			gridProcedureBreakdown.Columns.Add(col);
			gridProcedureBreakdown.Columns.Add(new GridColumn("FeeBilled",70,HorizontalAlignment.Right));
			gridProcedureBreakdown.Columns.Add(new GridColumn("InsPaid",70,HorizontalAlignment.Right));
			gridProcedureBreakdown.Columns.Add(new GridColumn("PatPort",70,HorizontalAlignment.Right));
			gridProcedureBreakdown.Columns.Add(new GridColumn("Deduct",70,HorizontalAlignment.Right));
			gridProcedureBreakdown.Columns.Add(new GridColumn("Writeoff",70,HorizontalAlignment.Right));
			gridProcedureBreakdown.ListGridRows.Clear();
			//NAMES-2 (record-names-2.md, section 6.1): each procedure by what it is and its date, not its number.
			Dictionary<long,string> dictProcTexts=Hx835_Proc.GetProcedureTexts(_hx835_Claim.ListProcs)??new Dictionary<long,string>();
			for(int i=0;i<_hx835_Claim.ListProcs.Count;i++) {
				//Logic mimics SheetUtil.getTable_EraClaimsPaid(...)
				Hx835_Proc hx835_Proc=_hx835_Claim.ListProcs[i];
				GridRow row=new GridRow();
				row.Tag=hx835_Proc;
				if(hx835_Proc.ProcNum==0) {
					row.Cells.Add(new GridCell(""));//ProcNum
				}
				else {
					row.Cells.Add(new GridCell(dictProcTexts.TryGetValue(hx835_Proc.ProcNum,out string procText) ? procText
						: RecordReferenceText.Of(RecordKind.Procedure,hx835_Proc.ProcNum)));//Procedure
				}
				row.Cells.Add(new GridCell(hx835_Proc.ProcCodeAdjudicated));//ProcCode
				string procDescript="";
				if(ProcedureCodes.IsValidCode(hx835_Proc.ProcCodeAdjudicated)) {
					ProcedureCode procedureCode=ProcedureCodes.GetProcCode(hx835_Proc.ProcCodeAdjudicated);
					procDescript=procedureCode.AbbrDesc;
				}
				row.Cells.Add(new GridCell(procDescript));//ProcDescript
				row.Cells.Add(new GridCell(EraShown.Amount(hx835_Proc,EnumEraAmount.Fee)));//FeeBilled
				row.Cells.Add(new GridCell(EraShown.Amount(hx835_Proc,EnumEraAmount.InsPaid)));//InsPaid
				row.Cells.Add(new GridCell(EraShown.Amount(hx835_Proc,EnumEraAmount.PatientPortion)));//PatPort
				row.Cells.Add(new GridCell(EraShown.Amount(hx835_Proc,EnumEraAmount.Deductible)));//Deduct
				row.Cells.Add(new GridCell(EraShown.Amount(hx835_Proc,EnumEraAmount.Writeoff)));//Writeoff
				gridProcedureBreakdown.ListGridRows.Add(row);
			}
			gridProcedureBreakdown.EndUpdate();
			textProcAdjAmtSum.Text=EraShown.Sum(_hx835_Claim.ListProcs.SelectMany(x => x.ListProcAdjustments));
		}

		private void FillAdjudicationInfo() {
			if(_hx835_Claim.ListAdjudicationInfo.Count==0) {
				gridAdjudicationInfo.Title="EOB Claim Adjudication Info (None Reported)";
			}
			else {
				gridAdjudicationInfo.Title="EOB Claim Adjudication Info";
			}
			gridAdjudicationInfo.BeginUpdate();
			gridAdjudicationInfo.Columns.Clear();
			gridAdjudicationInfo.Columns.Add(new UI.GridColumn("Description",100,HorizontalAlignment.Left) { IsWidthDynamic=true });
			gridAdjudicationInfo.Columns.Add(new UI.GridColumn("Value",100,HorizontalAlignment.Left) { IsWidthDynamic=true });
			gridAdjudicationInfo.ListGridRows.Clear();
			for(int i=0;i<_hx835_Claim.ListAdjudicationInfo.Count;i++) {
				Hx835_Info hx835_Info=_hx835_Claim.ListAdjudicationInfo[i];
				GridRow row=new GridRow();
				row.Tag=hx835_Info;
				row.Cells.Add(new UI.GridCell(hx835_Info.FieldName));//Description
				row.Cells.Add(new UI.GridCell(hx835_Info.GetValueShown()));//Value
				gridAdjudicationInfo.ListGridRows.Add(row);
			}
			gridAdjudicationInfo.EndUpdate();
		}

		private void FillSupplementalInfo() {
			if(_hx835_Claim.ListSupplementalInfo.Count==0) {
				gridSupplementalInfo.Title="EOB Supplemental Info (None Reported)";
			}
			else {
				gridSupplementalInfo.Title="EOB Supplemental Info";
			}
			gridSupplementalInfo.BeginUpdate();
			gridSupplementalInfo.Columns.Clear();
			const int colWidthAmt=80;
			gridSupplementalInfo.Columns.Add(new GridColumn("Description",100,HorizontalAlignment.Left) { IsWidthDynamic=true });
			gridSupplementalInfo.Columns.Add(new GridColumn("Amt",colWidthAmt,HorizontalAlignment.Right));
			gridSupplementalInfo.ListGridRows.Clear();
			for(int i=0;i<_hx835_Claim.ListSupplementalInfo.Count;i++) {
				Hx835_Info hx835_info=_hx835_Claim.ListSupplementalInfo[i];
				GridRow row=new GridRow();
				row.Tag=hx835_info;
				row.Cells.Add(hx835_info.FieldName);//Description
				row.Cells.Add(hx835_info.GetValueShown());//Amount
				gridSupplementalInfo.ListGridRows.Add(row);
			}
			gridSupplementalInfo.EndUpdate();
		}

		private void gridClaimAdjustments_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Hx835_Adj hx835_Adj=(Hx835_Adj)gridClaimAdjustments.ListGridRows[e.Row].Tag;
			MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(hx835_Adj.AdjCode+" "+hx835_Adj.AdjustRemarks+"\r\r"+hx835_Adj.ReasonDescript+"\r\n"+hx835_Adj.GetAmountShown());
			msgBoxCopyPaste.Show(this);//This window is just used to display information.
		}

		private void gridProcedureBreakdown_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Hx835_Proc hx835_Proc=(Hx835_Proc)gridProcedureBreakdown.ListGridRows[e.Row].Tag;
			FormEtrans835ProcEdit formEtrans835ProcEdit=new FormEtrans835ProcEdit(hx835_Proc);
			formEtrans835ProcEdit.Show(this);//This window is just used to display information.
		}

		private void gridAdjudicationInfo_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Hx835_Info hx835_Info=(Hx835_Info)gridAdjudicationInfo.ListGridRows[e.Row].Tag;
			MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(hx835_Info.FieldName+"\r\n"+hx835_Info.GetValueShown());
			msgBoxCopyPaste.Show(this);//This window is just used to display information.
		}

		private void gridSupplementalInfo_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Hx835_Info hx835_Info=(Hx835_Info)gridSupplementalInfo.ListGridRows[e.Row].Tag;
			MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(hx835_Info.FieldName+"\r\n"+hx835_Info.GetValueShown());
			msgBoxCopyPaste.Show(this);//This window is just used to display information.
		}
		
		private void butPrint_Click(object sender,EventArgs e) {
			Hx835_Claim hx835_Claim=EraL.GetForPaper(_hx835_Claim);
			if(hx835_Claim==null) {
				return;
			}
			Sheet sheet=SheetUtil.CreateSheet(SheetDefs.GetInternalOrCustom(SheetInternalType.ERA));
			X835 x835=(_x835.QuestionOfApi==null ? _x835 : hx835_Claim.Era).Copy();
			x835.ListClaimsPaid=new List<Hx835_Claim>();
			x835.ListClaimsPaid.Add(hx835_Claim); //Only print the current claim.
			SheetParameter.GetParamByName(sheet.Parameters,"ERA").ParamValue=x835;//Required param
			SheetParameter.GetParamByName(sheet.Parameters,"IsSingleClaimPaid").ParamValue=true;//Value is null if not set
			SheetFiller.FillFields(sheet);
			SheetPrinting.PrintEra(sheet,x835,isPreviewMode:true);
		}
		
	}
}