using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using System.Linq;
using CodeBase;

namespace OpenPmsDental {
	public partial class FormRpEraAutoProcessed:FormODBase {
		///<summary>A list of all X835Status values.</summary>
		List<X835Status> _listX835Statuses;
		///<summary>The data for the ERA grid's currently selected row.</summary>
		private EraRowData _eraRowDataSelected;
		///<summary>The data for the Claim grid's currently selected row.</summary>
		private ClaimRowData _claimRowDataSelected;

		///<summary></summary>
		public FormRpEraAutoProcessed() {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
		}

		///<summary></summary>
		private void FormRpEraAutoProcessed_Load(object sender,EventArgs e) {
			base.SetFilterControlsAndAction(() => RefreshGridEras(),dateRangePicker,textCarrier,textCheckTrace,comboClinics,listAutoProcessStatuses,checkShowAcknowledged,
				checkShowPreAuths,checkShowZeroPayments);
			SetFiltersAndDefaults();
			BuildContextMenuGridEras();
			BuildContextMenuGridClaims();
			_isOpeningTold=OpenPmsDentalBusiness.Api.ReportsArea.ReportOpenings.IsTold(OpenPmsDentalBusiness.Api.ApiOperations.GetEraAutoProcessedReport);
			_isOpening=_isOpeningTold;
			FillGridEras();
			FillGridClaims(null);//Just to init columns for the Claims and Claim Adjustment Procedures grids.
		}

		///<summary>Populate filters and set default selections.</summary>
		private void SetFiltersAndDefaults() {
			//We always get X835s for all X835Statuses, so we fill this list once on load.
			_listX835Statuses=Enum.GetValues(typeof(X835Status)).AsEnumerable<X835Status>().ToList();
			if(PrefC.HasClinicsEnabled) {
				comboClinics.IsAllSelected=true;//Defaults to 'All' so that 835s with missing clinic will show.
			}
			if(!PrefC.GetBool(PrefName.EraShowStatusAndClinic)) {
				comboClinics.Visible=false;
			}
			dateRangePicker.SetDateTimeFrom(DateTime.Today.AddDays(-7));
			dateRangePicker.SetDateTimeTo(DateTime.Today);
			List<X835AutoProcessed> listX835AutoProcessedValues=Enum.GetValues(typeof(X835AutoProcessed)).AsEnumerable<X835AutoProcessed>().ToList();
			for(int i=0;i<listX835AutoProcessedValues.Count;i++) {
				if(listX835AutoProcessedValues[i]==X835AutoProcessed.None) {
					continue;
				}
				listAutoProcessStatuses.Items.Add(Lan.g(this,listX835AutoProcessedValues[i].GetDescription()),listX835AutoProcessedValues[i]);
			}
			listAutoProcessStatuses.SetAll(true);
			//M2-ERA (25.4): Show PreAuths and Show $0 Payments start as this user left them (both on by default, as in 24.3).
			EraAutoProcessedReportFilters eraAutoProcessedReportFilters=EraAutoProcessedReportFilters.GetForUser(GetUserNumCur());
			checkShowPreAuths.Checked=eraAutoProcessedReportFilters.DoShowPreAuths;
			checkShowZeroPayments.Checked=eraAutoProcessedReportFilters.DoShowZeroPayments;
		}

		///<summary>M2-ERA: the user whose report filter choices are remembered.</summary>
		private long GetUserNumCur() {
			if(Security.CurUser==null) {
				return 0;
			}
			return Security.CurUser.UserNum;
		}

		///<summary>Builds the context menu for the ERAs grid.</summary>
		private void BuildContextMenuGridEras() {
			List<ToolStripItem> listMenuItems=new List<ToolStripItem>();
			listMenuItems.Add(new ToolStripMenuItem(Lan.g(this,"Acknowledge"),null,new EventHandler(MenuItemAcknowledge_Click)));
			ContextMenuStrip contextMenu=new ContextMenuStrip();
			contextMenu.Items.AddRange(listMenuItems.ToArray());
			gridEras.ContextMenuStrip=contextMenu;
			gridEras.DoAddGridItemsToContextMenuStrip=true;
		}

		///<summary>Builds the context menu for the Claims grid.</summary>
		private void BuildContextMenuGridClaims() {
			gridClaims.FuncGetCellToolTip=(gridRow,idxCol) => idxCol==0 && gridRow.Cells[0].Text=="" && ((ClaimRowData)gridRow.Tag).MayBeProcessed ? ((ClaimRowData)gridRow.Tag).ToolTipNotEntered : "";//Recd
			List<ToolStripItem> listMenuItems=new List<ToolStripItem>();
			listMenuItems.Add(new ToolStripMenuItem(Lan.g(this,"Go to Account"),null,new EventHandler(MenuItemGoToAccount_Click)));
			listMenuItems.Add(new ToolStripMenuItem(Lan.g(this,"Process Unsent Claims of the Next Insurance"),null,new EventHandler(MenuItemProcessSecondaryClaims_Click)));
			ContextMenuStrip contextMenu=new ContextMenuStrip();
			contextMenu.Items.AddRange(listMenuItems.ToArray());
			gridClaims.ContextMenuStrip=contextMenu;
			gridClaims.DoAddGridItemsToContextMenuStrip=true;
		}

		///<summary>Fill the ERAs grid. Asks for the data every time it is called.</summary>
		private void FillGridEras() {
			#region Get data
			DateTime dateFrom=dateRangePicker.GetDateTimeFrom();
			DateTime dateTo=dateRangePicker.GetDateTimeTo(true);
			bool showStatusAndClinics=PrefC.GetBool(PrefName.EraShowStatusAndClinic);
			List<long> listClinicNumsSelected=GetSelectedClinicNums();
			string carrierName=textCarrier.Text;
			string checkTraceNum=textCheckTrace.Text;
			List<X835AutoProcessed> listX835AutoProcessedsSelected=listAutoProcessStatuses.GetListSelected<X835AutoProcessed>();
			bool doIncludeAcknowledged=checkShowAcknowledged.Checked;
			bool areAllClinicsSelected=comboClinics.IsAllSelected;
			//M2-ERA (25.4): hide ERAs whose claims are all PreAuths, or whose payment is $0, when unchecked. Remembered for this user.
			bool doShowPreAuths=checkShowPreAuths.Checked;
			bool doShowZeroPayments=checkShowZeroPayments.Checked;
			if(InsurancePaymentReads.IsOn()) {
				EraAutoProcessedReportFilters.SetForUser(GetUserNumCur(),doShowPreAuths,doShowZeroPayments);
				Reads_Ask(new EraListFilter { DateFrom=dateFrom,DateTo=dateTo,CarrierName=carrierName,TransRefNum=checkTraceNum,ListAutoProcessed=listX835AutoProcessedsSelected,
					HasAcknowledged=doIncludeAcknowledged,HasPreauths=doShowPreAuths,HasZeroPayments=doShowZeroPayments,
					ListClinicNums=PrefC.HasClinicsEnabled && showStatusAndClinics && !areAllClinicsSelected ? listClinicNumsSelected : null });
				return;
			}
			DrawGridEras(null);
			ProgressWin progressOD=new ProgressWin();
			progressOD.ActionMain=() => {
				EtransL.AddMissingEtrans835s(dateFrom,dateTo);
			};
			progressOD.ShowDialog();
			if(progressOD.IsCancelled) {
				MsgBox.Show(this,"Cancel was clicked before the ERA table could finish loading. Click Refresh to load ERAs.");
				return;
			}
			EraAutoProcessedReportFilters.SetForUser(GetUserNumCur(),doShowPreAuths,doShowZeroPayments);
			EraData eraData=new EraData();
			progressOD=new ProgressWin();
			progressOD.ActionMain=() => {
				eraData=EtransL.GetEraDataFiltered(showStatusAndClinics,_listX835Statuses,listClinicNumsSelected,
					amountMin:"",amountMax:"",dateFrom,dateTo,carrierName,checkTraceNum,controlId:"",includeAutomatableCarriersOnly:false,
					areAllClinicsSelected,listX835AutoProcessedsSelected,doIncludeAcknowledged,doShowPreAuths,doShowZeroPayments);
				List<Hx835_ShortClaimProc> listHx835_ShortClaimProcs=Hx835_ShortClaimProc.RefreshForClaims(eraData.ListAttached.Select(x => x.ClaimNum).ToList());
				eraData.ListSums=eraData.ListEtrans835s.Select(x => {
					List<long> listClaimNumsForRow=eraData.ListAttached.FindAll(y => y.EtransNum==x.EtransNum).Select(y => y.ClaimNum).ToList();
					return MakeSums(listHx835_ShortClaimProcs.FindAll(y => listClaimNumsForRow.Contains(y.ClaimNum)));
				}).ToList();
			};
			progressOD.ShowDialog();
			if(progressOD.IsCancelled) {
				MsgBox.Show(this,"Cancel was clicked before the ERA table could finish loading. Click Refresh to load ERAs.");
				return;
			}
			#endregion Get data
			DrawGridEras(eraData);
		}

		private EraDataSums MakeSums(List<Hx835_ShortClaimProc> listHx835_ShortClaimProcs) {
			return new EraDataSums { InsPayEst=listHx835_ShortClaimProcs.Sum(x => x.InsPayEst),InsPayAmt=listHx835_ShortClaimProcs.Sum(x => x.InsPayAmt),
				WriteOffEst=CalcWriteOffEstSumForRow(listHx835_ShortClaimProcs),WriteOff=listHx835_ShortClaimProcs.Sum(x => x.WriteOff) };
		}

		///<summary>Null: empty, with its columns.</summary>
		private void DrawGridEras(EraData eraData) {
			bool showStatusAndClinics=PrefC.GetBool(PrefName.EraShowStatusAndClinic);
			gridEras.BeginUpdate();
			gridEras.Columns.Clear();
			gridEras.ListGridRows.Clear();
			#region Initilize columns
			gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Patient Name"),250));
			gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Carrier Name"),250));
			if(showStatusAndClinics) {
				gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Status"),80,HorizontalAlignment.Center));
			}
			gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Date"),80,GridSortingStrategy.DateParse));
			if(showStatusAndClinics && PrefC.HasClinicsEnabled) {
				gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Clinic"),80,HorizontalAlignment.Center));
			}
			gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","EraPaid"),63,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","InsEst"),63,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","InsPaid"),63,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","InsVar"),63,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","W/O Est"),63,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","Writeoff"),63,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridEras.Columns.Add(new GridColumn(Lan.g("TableEtrans835s","W/O Var"),63,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			#endregion Initilize columns
			#region Fill rows
			for(int i=0;i<(eraData?.ListEtrans.Count??0);i++) {
				Etrans835 etrans835=eraData.ListEtrans835s[i];
				List<Etrans835Attach> listEtrans835Attaches=eraData.ListAttached.FindAll(x => x.EtransNum==etrans835.EtransNum);
				double insEstSum=eraData.ListSums[i].InsPayEst;
				double insPaidSum=eraData.ListSums[i].InsPayAmt;
				double writeOffSum=eraData.ListSums[i].WriteOff;
				double writeOffEstSum=eraData.ListSums[i].WriteOffEst;
				GridRow row=new GridRow();
				row.Cells.Add(Hx835_Name.GetTextShown(etrans835.PatientName));
				row.Cells.Add(etrans835.PayerName);
				if(showStatusAndClinics) {
					row.Cells.Add(etrans835.Status.GetDescription());
				}
				row.Cells.Add(eraData.ListEtrans[i].DateTimeTrans.ToShortDateString());
				if(showStatusAndClinics && PrefC.HasClinicsEnabled) {
					string clinicAbbr=GetClinicAbbrForEraGridRow(listEtrans835Attaches,eraData.ListEtrans[i]);
					row.Cells.Add(clinicAbbr);
				}
				row.Cells.Add(eraData.HashSetInsPaidNotRead.Contains(etrans835.EtransNum) ? "" : etrans835.InsPaid.ToStringNetFx("f"));
				row.Cells.Add(insEstSum.ToStringNetFx("f"));
				row.Cells.Add(insPaidSum.ToStringNetFx("f"));
				row.Cells.Add((insEstSum-insPaidSum).ToStringNetFx("f"));
				row.Cells.Add(writeOffEstSum.ToStringNetFx("f"));
				row.Cells.Add(writeOffSum.ToStringNetFx("f"));
				row.Cells.Add((writeOffEstSum-writeOffSum).ToStringNetFx("f"));
				row.Tag=new EraRowData(etrans835,eraData.ListEtrans[i]);
				gridEras.ListGridRows.Add(row);
			}
			#endregion Fill rows
			gridEras.EndUpdate();
		}

		///<summary>If no clinics are selected, we select All.</summary>
		private List<long> GetSelectedClinicNums() {
			List<long> listClinicNums=new List<long>();
			if(PrefC.HasClinicsEnabled) {
				if(comboClinics.ListClinicNumsSelected.Count==0) {
					comboClinics.IsAllSelected=true;//All clinics.
				}
				listClinicNums=comboClinics.ListClinicNumsSelected;
			}
			return listClinicNums;
		}

		///<summary>Determines the string to put in the Clinic column of the ERAs grid. ERAs may have claims from multiple cliinics.</summary>
		private string GetClinicAbbrForEraGridRow(List<Etrans835Attach> listAttached,Etrans etrans) {
			List<long> listClinicNums=listAttached.Select(x => x.ClinicNum).Distinct().ToList();
			string clinicAbbr="";
			if(listClinicNums.Count==1) {
				if(listClinicNums[0]==0) {
					clinicAbbr=Lan.g(this,"Unassigned");
				}
				else {
					clinicAbbr=Clinics.GetAbbr(listClinicNums[0]);
				}
			}
			else if(listClinicNums.Count>1) {
				clinicAbbr="("+Lan.g(this,"Multiple")+")";
			}
			return clinicAbbr;
		}

		///<summary>Sums the estimated writeoffs for the list of ClaimProcs. Uses the WriteOffEstOverride if it isn't -1.</summary>
		private double CalcWriteOffEstSumForRow(List<Hx835_ShortClaimProc> listHx835_ShortClaimProcs) {
			double sum=0;
			for(int i=0;i<listHx835_ShortClaimProcs.Count;i++) {
				if(!CompareDouble.IsEqual(listHx835_ShortClaimProcs[i].WriteOffEstOverride,-1)) {
					sum+=listHx835_ShortClaimProcs[i].WriteOffEstOverride;
				}
				else if(!CompareDouble.IsEqual(listHx835_ShortClaimProcs[i].WriteOffEst,-1)) {
					sum+=listHx835_ShortClaimProcs[i].WriteOffEst;
				}
			}
			return sum;
		}

		///<summary></summary>
		private void butRefresh_Click(object sender,EventArgs e) {
			RefreshGridEras();
		}

		private void RefreshGridEras() {
			gridEras.SetAll(false);
			FillGridClaims(null);//Passing null will clear the Claims and Claim Procedure Adjustments grids.
			FillGridEras();
		}

		///<summary>Updates Etrans835.IsApproved to true for each selected row in the ERA grid.</summary>
		private void MenuItemAcknowledge_Click(object sender,EventArgs e) {
			AcknowledgeErasSelected();
		}

		///<summary>Updates Etrans835.IsApproved to true for each selected row in the ERA grid.</summary>
		private void butAcknowledge_Click(object sender,EventArgs e) {
			AcknowledgeErasSelected();
		}

		///<summary>Sets Etrans835.IsApproved to true for all selected ERAs and updates them.
		///If checkShowAcknowledged isn't checked, acknowledged rows are removed from the grid.</summary>
		private void AcknowledgeErasSelected() {
			List<int> listIndicesSelected=gridEras.SelectedIndices.ToList();
			if(listIndicesSelected.IsNullOrEmpty()) {
				MsgBox.Show(this,"No ERAs are selected.");
				return;
			}
			Cursor=Cursors.WaitCursor;
			//CLAIMS-MOVE-3: the summaries not yet approved are saved first, through the OpenPMS API's acknowledgeEras when it serves the claims area.
			List<int> listIndicesToApprove=listIndicesSelected.FindAll(x => !((EraRowData)gridEras.ListGridRows[x].Tag).Etrans835ForRow.IsApproved);
			bool wasUpdateMade;
			try {
				wasUpdateMade=ClaimsAreaRouted.AcknowledgeEras(listIndicesToApprove.Select(x => ((EraRowData)gridEras.ListGridRows[x].Tag).Etrans835ForRow).ToList());
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				Cursor=Cursors.Default;
				OpenPmsDentalBusiness.Api.ApiLog.Write("CLAIMS-MOVE: acknowledging ERAs failed: "+ex.ToLogLine());
				MessageBox.Show(this,ex.Message);
				return;
			}
			gridEras.BeginUpdate();
			for(int i=listIndicesToApprove.Count-1;i>=0;i--) {
				if(!checkShowAcknowledged.Checked) {
					gridEras.ListGridRows.RemoveAt(listIndicesToApprove[i]);
				}
			}
			gridEras.EndUpdate();
			FillGridClaims(null);//Passing null will clear the Claims and Claim Procedure Adjustments grids.
			Cursor=Cursors.Default;
			if(!wasUpdateMade) {
				MsgBox.Show(this,"All selected ERAs are already acknowledged.");
			}
		}

		///<summary>Opens the ERA that was double clicked.</summary>
		private void gridEras_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			EraRowData eraRowDataSelected=gridEras.SelectedTag<EraRowData>();
			EtransL.ViewFormForEra(eraRowDataSelected.EtransForRow,this);
		}

		///<summary>Refreshes the Claims grid to show claims for the selected ERA. If multiple ERAs are selected, claims for the first selected row are shown.</summary>
		private void gridEras_MouseUp(object sender,MouseEventArgs e) {
			RefreshGridClaims();
		}

		///<summary>This button is only visible when the selected ERA has multiple EOBs.
		///Forces a refresh of the Claims grid even though the Selected ERA has not changed so that the user can select a new EOB.</summary>
		private void butSelectEob_Click(object sender,EventArgs e) {
			RefreshGridClaims(doForceRefresh:true);
		}

		///<summary>Only refreshes if new ERA selected is different from the old one, or if we are forcing a refresh to allow the user to select a new EOB.</summary>
		private void RefreshGridClaims(bool doForceRefresh=false) {
			EraRowData eraRowDataSelectedNew=gridEras.SelectedTag<EraRowData>();
			if(!doForceRefresh 
				&& _eraRowDataSelected!=null 
				&& eraRowDataSelectedNew!=null 
				&& _eraRowDataSelected.EtransForRow.EtransNum==eraRowDataSelectedNew.EtransForRow.EtransNum)
			{
				return;//Same ERA was selected, so we don't need to refill the claims grid.
			}
			FillGridClaims(eraRowDataSelectedNew);
		}

		///<summary>Passing null will clear the Claims Claim Procedure Adjustments grids. Gets data from the DB each time it is filled.</summary>
		private void FillGridClaims(EraRowData eraRowData) {
			Cursor=Cursors.WaitCursor;
			butSelectEob.Visible=false;
			_eraRowDataSelected=eraRowData;
			gridClaims.BeginUpdate();
			gridClaims.Columns.Clear();
			gridClaims.ListGridRows.Clear();
			#region Init columns
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","Recd"),65,HorizontalAlignment.Center));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","Patient Name"),236));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","Type"),80,HorizontalAlignment.Center));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","DateService"),80,GridSortingStrategy.DateParse));
			if(PrefC.HasClinicsEnabled) {
				gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","Clinic"),80,HorizontalAlignment.Center));//Consider translation category name.
			}
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","EraPaid"),60,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","InsEst"),60,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","InsPaid"),60,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","InsVar"),60,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","W/O Est"),60,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","Writeoff"),60,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","W/O Var"),60,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","Supp?"),65,HorizontalAlignment.Center));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","ClaimAdj?"),65,HorizontalAlignment.Center));
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","MoreClaims?"),79,HorizontalAlignment.Center));
			//B-ERA (25.2): for a claim that is not received, the entries of "Don't auto-process claims w/ these CARCs" it carries, e.g. "CO-97 on procedure Z0220".
			gridClaims.Columns.Add(new GridColumn(Lan.g("TableEtrans835Claims","CARC Hold"),100));//Last column: the grid widens it to fill the rest.
			#endregion Init columns
			if(eraRowData==null || EraL.IsReadThroughApi) {
				gridClaims.EndUpdate();
				FillGridClaimProcedureAdjustments(null);
				Cursor=Cursors.Default;
				Reads_AskClaims(eraRowData?.EtransForRow.EtransNum??0);
				return;
			}
			#region Get ERA data 
			string messageText835=EtransMessageTexts.GetMessageText(eraRowData.EtransForRow.EtransMessageTextNum);
			Etrans etrans=eraRowData.EtransForRow;
			string tranSetIdSelected=GetTranSetIdForEobSelected(etrans,messageText835);
			if(tranSetIdSelected==null) {//Only null if user was prompted to select an EOB and they canceled instead of choosing one.
				_eraRowDataSelected=null;
				gridClaims.EndUpdate();
				FillGridClaimProcedureAdjustments(null);
				Cursor=Cursors.Default;
				return;
			}
			List<Etrans835Attach> listEtrans835Attaches=Etrans835Attaches.GetForEtrans(etrans.EtransNum);
			X835 x835=new X835(etrans,messageText835,tranSetIdSelected,listEtrans835Attaches);
			x835.RefreshAttachesAndClaimProcsFromDb(out listEtrans835Attaches,out List<Hx835_ShortClaimProc> listShortClaimProcs);
			List<long> listClaimNums=x835.ListClaimsPaid.Select(x => x.ClaimNum).Where(x => x!=0).ToList();
			List<Hx835_ShortClaim> listHx835_ShortClaims=Hx835_ShortClaim.GetClaimsFromClaimNums(listClaimNums);
			List<long> listProcNumsOnClaims=listShortClaimProcs.Select(x => x.ProcNum).Where(x => x!=0).ToList();
			List<Hx835_ShortClaimProc> listHx835_ShortClaimProcsForUnsentClaimsAll=Hx835_ShortClaimProc.GetUnsentForProcNums(listProcNumsOnClaims);
			#endregion Get ERA data
			AddRowsClaims(x835,listHx835_ShortClaims,listShortClaimProcs,listEtrans835Attaches,listHx835_ShortClaimProcsForUnsentClaimsAll);
			gridClaims.EndUpdate();
			Cursor=Cursors.Default;
		}

		///<summary>Read through the OpenPMS API, the lists are empty and each claim has what they are for (Hx835_Claim.StateOfApi).</summary>
		private void AddRowsClaims(X835 x835,List<Hx835_ShortClaim> listHx835_ShortClaims,List<Hx835_ShortClaimProc> listShortClaimProcs,List<Etrans835Attach> listEtrans835Attaches,
			List<Hx835_ShortClaimProc> listHx835_ShortClaimProcsForUnsentClaimsAll)
		{
			List<EraCarcRule> listEraCarcRules=EraCarcRules.GetRulesFromPref();//B-ERA
			#region Fill rows
			for(int i=0;i<x835.ListClaimsPaid.Count;i++) {
				Hx835_Claim hx835_Claim=x835.ListClaimsPaid[i];
				Claim claimOfApi=hx835_Claim.StateOfApi?.Claim;
				Hx835_ShortClaim shortClaim=claimOfApi!=null ? new Hx835_ShortClaim(claimOfApi) : listHx835_ShortClaims.FirstOrDefault(x => x.ClaimNum==hx835_Claim.ClaimNum);//Will be null if no claim is attached.
				string claimStatus="";
				bool isClaimPaidProcessed=false;
				if(hx835_Claim.IsProcessed(listShortClaimProcs,listEtrans835Attaches)) {
					isClaimPaidProcessed=true;
					claimStatus="X";
				}
				else if((hx835_Claim.IsAttachedToClaim && hx835_Claim.ClaimNum==0) || !hx835_Claim.IsAttachedToClaim) {
					claimStatus=Lan.g("TableETrans835Claims","No Claim Attached");
				}
				string stringDateService=EraShown.DatesService(hx835_Claim);
				string stringClaimType="";
				string stringClinic="";
				string stringInsEst="";
				string stringInsPaid="";
				string stringInsEstVar="";
				string stringWriteoff="";
				string stringWriteoffEst="";
				string stringWriteOffVar="";
				string stringOtherUnsentClaims="";
				List<Hx835_ShortClaimProc> listHx835_ShortClaimProcsForClaim=new List<Hx835_ShortClaimProc>();
				List<Hx835_ShortClaimProc> listHx835_ShortClaimProcsForUnsentClaims=new List<Hx835_ShortClaimProc>();
				if(shortClaim!=null) {
					listHx835_ShortClaimProcsForClaim=listShortClaimProcs.FindAll(x => x.ClaimNum==shortClaim.ClaimNum);
					Enum.TryParse(shortClaim.ClaimType,out EnumClaimType claimType);
					stringClaimType=claimType.GetDescription();
					stringClinic=Clinics.GetAbbr(shortClaim.ClinicNum);
					if(stringClinic.IsNullOrEmpty()) {
						stringClinic=Lan.g("TableEtrans835Claims","Unassigned");
					}
					EraDataSums eraDataSums=hx835_Claim.StateOfApi?.Sums??MakeSums(listHx835_ShortClaimProcsForClaim);
					double insPaySum=eraDataSums.InsPayAmt;
					double insEstSum=eraDataSums.InsPayEst;
					double writeOffSum=eraDataSums.WriteOff;
					double writeOffEstSum=eraDataSums.WriteOffEst;
					stringInsEst=insEstSum.ToStringNetFx("f");
					stringInsPaid=insPaySum.ToStringNetFx("f");
					stringInsEstVar=(insEstSum-insPaySum).ToStringNetFx("f");
					stringWriteoff=writeOffSum.ToStringNetFx("f");
					stringWriteoffEst=writeOffEstSum.ToStringNetFx("f");
					stringWriteOffVar=(writeOffEstSum-writeOffSum).ToStringNetFx("f");
					listHx835_ShortClaimProcsForUnsentClaims=FilterClaimProcsForUnsentClaims(listHx835_ShortClaimProcsForUnsentClaimsAll,listHx835_ShortClaimProcsForClaim);
					if(listHx835_ShortClaimProcsForUnsentClaims.Count>0 || hx835_Claim.StateOfApi?.HasUnsentClaims==true) {
						stringOtherUnsentClaims="X";
					}
				}
				string stringSupplemental="";
				if(hx835_Claim.GetIsSupplemental(listEtrans835Attaches,listShortClaimProcs)) {
					stringSupplemental="X";
				}
				string stringClaimAdjustments="";
				//If any procedures on the claim have a claim adjustment on the ERA
				if(hx835_Claim.ListProcs.SelectMany(x => x.ListProcAdjustments).Count()>0) {
					stringClaimAdjustments="X";
				}
				GridRow row=new GridRow();
				row.Cells.Add(claimStatus);
				row.Cells.Add(hx835_Claim.PatientName.GetShown());
				row.Cells.Add(stringClaimType);
				row.Cells.Add(stringDateService);
				if(PrefC.HasClinicsEnabled) {
					row.Cells.Add(stringClinic);
				}
				row.Cells.Add(EraShown.Amount(hx835_Claim,EnumEraAmount.InsPaid));
				row.Cells.Add(stringInsEst);
				row.Cells.Add(stringInsPaid);
				row.Cells.Add(stringInsEstVar);
				row.Cells.Add(stringWriteoffEst);
				row.Cells.Add(stringWriteoff);
				row.Cells.Add(stringWriteOffVar);
				row.Cells.Add(stringSupplemental);
				row.Cells.Add(stringClaimAdjustments);
				row.Cells.Add(stringOtherUnsentClaims);
				string stringCarcHold="";//B-ERA
				if(!isClaimPaidProcessed) {
					stringCarcHold=EraCarcRules.GetDescription(EraCarcRules.GetMatches(listEraCarcRules,hx835_Claim));
				}
				row.Cells.Add(stringCarcHold);
				row.Tag=new ClaimRowData(hx835_Claim,isClaimPaidProcessed || hx835_Claim.MayBeProcessed(listShortClaimProcs,listEtrans835Attaches),shortClaim,listHx835_ShortClaimProcsForUnsentClaims);
				EraMissing eraMissing=isClaimPaidProcessed ? new EraMissing() : EraAmountMissing.Get(hx835_Claim,listShortClaimProcs,listEtrans835Attaches);
				((ClaimRowData)row.Tag).ToolTipNotEntered=eraMissing.IsOpen ? EraAmountMissing.GetText(eraMissing) : EraUnlinkedPayments.GetToolTipNotEntered(hx835_Claim);
				gridClaims.ListGridRows.Add(row);
			}
			#endregion Fill rows
		}

		///<summary>Takes a list of Hx835_ShortClaimProcs for unsent claims that share one or more procedures with any claim on the selected ERA,
		///and the list of Hx835_shortClaimProcs for the current claim being processed on the claim grid. Returns a list of Hx835_ShortClaimProcs for unsent claims that share one
		///or more procedures with the current claim.///</summary>
		private List<Hx835_ShortClaimProc> FilterClaimProcsForUnsentClaims(List<Hx835_ShortClaimProc> listHx835_ShortClaimProcsForUnsentClaims,
			List<Hx835_ShortClaimProc> listHx835_ShortClaimProcsForClaim)
		{
			if(listHx835_ShortClaimProcsForUnsentClaims.Count==0 || listHx835_ShortClaimProcsForClaim.Count==0) {
				return new List<Hx835_ShortClaimProc>();
			}
			List<long> listProcNumsForClaim=listHx835_ShortClaimProcsForClaim.Select(x => x.ProcNum).ToList();
			//Get all claimprocs for unsent claims. Make sure they are not for our current claim.
			return listHx835_ShortClaimProcsForUnsentClaims.FindAll(x => x.ClaimNum!=listHx835_ShortClaimProcsForClaim[0].ClaimNum && listProcNumsForClaim.Contains(x.ProcNum));
		}

		///<summary>Etrans from 14.2 or older versions can represent multiple EOBs. These should be rare, but we need to prompt the user
		///when they select one of these etrans to ask which EOB they want to populate the claims grid with.
		///If a blank string is returned, the user was prompted to select an EOB and hit cancel.</summary>
		private string GetTranSetIdForEobSelected(Etrans etrans,string messageText835) {
			X12object x12object=new X12object(messageText835);
			List<string> listTranSetIds=x12object.GetTranSetIds();
			string transSetIdSelected=etrans.TranSetId835;
			if(listTranSetIds.Count>=2 && etrans.TranSetId835=="") {
				using FormEtrans835PickEob formEtrans835PickEob=new FormEtrans835PickEob(listTranSetIds,messageText835,etrans,doOpenEtrans835:false);
				Cursor=Cursors.Default;
				formEtrans835PickEob.ShowDialog();
				Cursor=Cursors.WaitCursor;
				transSetIdSelected=formEtrans835PickEob.TransSetIdSelected;//May be null if user closed without picking an EOB.
				butSelectEob.Visible=true;
			}
			return transSetIdSelected;
		}

		///<summary>Goes to the patients account for the selected claim.</summary>
		private void MenuItemGoToAccount_Click(object sender,EventArgs e) {
			if(gridClaims.GetSelectedIndex()==-1) {
				MsgBox.Show(this,"No claim is selected.");
				return;
			}
			Hx835_Claim hx835_Claim=gridClaims.SelectedTag<ClaimRowData>().Hx835_Claim_;
			if(hx835_Claim==null) {
				MsgBox.Show(this,"No claim is selected.");
				return;
			}
			EtransL.GoToAccountForHx835_Claim(hx835_Claim);
		}

		///<summary>Validates that the selected claim has procedures that are on one or more claims of the next insurance (Open Dental 26.1: after a
		///claim of any ordinal, see Claims.GetNextOrdinalClaimsNotReceived) with a status of Unsent, Hold Until Prior Received or Hold for In Process.
		///If so, the user is prompted to send these claims, change there status to "Waiting to send", or do nothing.</summary>
		private void MenuItemProcessSecondaryClaims_Click(object sender,EventArgs e) {
			ClaimRowData claimRowDataSelected=gridClaims.SelectedTag<ClaimRowData>();
			if(claimRowDataSelected==null) {
				MsgBox.Show(this,"No claim is selected.");
				return;
			}
			List<Hx835_ShortClaimProc> listHx835_ShortClaimProcsForUnsentClaims=claimRowDataSelected.ListHx835_ShortClaimProcsForUnsentClaims;
			bool isReadThroughApi=claimRowDataSelected.Hx835_Claim_.StateOfApi!=null;
			if(isReadThroughApi ? !claimRowDataSelected.Hx835_Claim_.StateOfApi.HasUnsentClaims : listHx835_ShortClaimProcsForUnsentClaims.IsNullOrEmpty()) {
				MsgBox.Show(this,"There are no unsent claims for the procedures on the selected claim.");
				return;
			}
			Hx835_ShortClaim hx835_ShortClaim=claimRowDataSelected.Hx835_ShortClaim_;
			List<ClaimProc> listClaimProcsForClaim=isReadThroughApi ? new List<ClaimProc>() : ClaimProcs.RefreshForClaim(hx835_ShortClaim.ClaimNum);
			//Open Dental 26.1 (M2-CLAIMRCV): the claims of the next insurance after the selected claim, of any ordinal, as the prompt finds them.
			//Read through the OpenPMS API, applyNextInsuranceClaims below says it.
			if(!isReadThroughApi && Claims.GetNextOrdinalClaimsNotReceived(listClaimProcsForClaim,includeHoldForInProcess:true).Count==0) {
				MsgBox.Show(this,"There are unsent claim(s) for one or more procedures on the selected claim, "
					+"but none of them are for the next insurance with a status of 'Unsent', 'Hold Until Prior Received', or 'Hold for In Process'. "
					+"Please go to the account to send them.");
				return;
			}
			//The selected claim must be recieved and processed properly before we can send the next insurance's claims.
			if(hx835_ShortClaim.ClaimStatus!="R" || !claimRowDataSelected.MayBeProcessed) {//R=Received
				MsgBox.Show(this,"The selected claim must be received before claims of the next insurance can be sent.");
				return;
			}
			bool isClaimsAreaServed;
			try {
				isClaimsAreaServed=OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//The API owns the claims area and does not answer: nothing is written.
				MessageBox.Show(this,ex.Message);
				return;
			}
			if(isClaimsAreaServed) {
				//CLAIMS-MOVE G25: applyNextInsuranceClaims checks again in the program's order and words, always asks the next insurance's question
				//(the program's asker; a Print answer's claims printed here) and applies it as sendClaims does.
				Hx835_Claim hx835_Claim=claimRowDataSelected.Hx835_Claim_;
				if(!ClaimsEraRouted.ApplyNextInsuranceClaims(hx835_Claim.Era.EtransSource.EtransNum,hx835_Claim.ClpSegmentIndex,hx835_ShortClaim.ClaimNum,
					out string errorText) && errorText!="")
				{
					MessageBox.Show(this,errorText);
				}
				return;
			}
			ClaimL.PromptForPrimaryOrSecondaryClaim(listClaimProcsForClaim);
		}

		///<summary>Opens the Edit Claim window for the claim if one is attached to the Hx835_Claim for the row.</summary>
		private void gridClaims_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Hx835_Claim hx835_Claim=gridClaims.SelectedTag<ClaimRowData>().Hx835_Claim_;
			if(hx835_Claim.ClaimNum==0) {
				MsgBox.Show(this,"The selected claim payment is not attached to a claim.");
				return;
			}
			if(!Security.IsAuthorized(EnumPermType.ClaimView)) {
				return;
			}
			using FormClaimEdit formClaimEdit=ClaimEditL.TryMake(this,hx835_Claim.ClaimNum);
			formClaimEdit?.ShowDialog();//Modal, because the user could edit information in this window.
		}

		///<summary>Only refreshes the Claim Procedure Adjustments grid if the new claim selected is different from the previous one.</summary>
		private void gridClaims_SelectionCommitted(object sender,EventArgs e) {
			ClaimRowData claimRowDataSelectedNew=gridClaims.SelectedTag<ClaimRowData>();
			if(_claimRowDataSelected!=null
				&& claimRowDataSelectedNew!=null
				&& _claimRowDataSelected.Hx835_Claim_.Era.EtransSource.EtransNum==claimRowDataSelectedNew.Hx835_Claim_.Era.EtransSource.EtransNum
				&& _claimRowDataSelected.Hx835_Claim_.ClpSegmentIndex==claimRowDataSelectedNew.Hx835_Claim_.ClpSegmentIndex)
			{
				return;//Same claim was selected, so we don't need to refill the claim procedure detail grid.
			}
			FillGridClaimProcedureAdjustments(claimRowDataSelectedNew);
		}

		///<summary>Passing null will clear the grid.</summary>
		private void FillGridClaimProcedureAdjustments(ClaimRowData claimRowData) {
			_claimRowDataSelected=claimRowData;
			gridClaimProcedureAdjustments.BeginUpdate();
			gridClaimProcedureAdjustments.Columns.Clear();
			gridClaimProcedureAdjustments.ListGridRows.Clear();
			#region Init columns
			int widthProcColumn=35;
			int widthProcCodeColumn=70;
			int widthDescriptionColumn=200;
			int widthAdjAmtColumn=65;
			int widthReasonColumn=gridClaimProcedureAdjustments.Width-10-widthProcColumn-widthProcCodeColumn-widthDescriptionColumn-widthAdjAmtColumn;
			gridClaimProcedureAdjustments.Columns.Add(new GridColumn(Lan.g("TableEtrans835ClaimProcedureAdjustments","Proc"),widthProcColumn,HorizontalAlignment.Center));
			gridClaimProcedureAdjustments.Columns.Add(new GridColumn(Lan.g("TableEtrans835ClaimProcedureAdjustments","ProcCode"),widthProcCodeColumn));
			gridClaimProcedureAdjustments.Columns.Add(new GridColumn(Lan.g("TableEtrans835ClaimProcedureAdjustments","Description"),widthDescriptionColumn));
			gridClaimProcedureAdjustments.Columns.Add(new GridColumn(Lan.g("TableEtrans835ClaimProcedureAdjustments","Reason"),widthReasonColumn));
			gridClaimProcedureAdjustments.Columns.Add(new GridColumn(Lan.g("TableEtrans835ClaimProcedureAdjustments","AdjAmt"),
				widthAdjAmtColumn,HorizontalAlignment.Right,GridSortingStrategy.AmountParse));
			#endregion Init columns
			if(claimRowData==null) {
				gridClaimProcedureAdjustments.EndUpdate();
				return;
			}
			#region Fill rows
			int procCount=1;
			for(int i=0;i<claimRowData.Hx835_Claim_.ListProcs.Count;i++) {
				Hx835_Proc hx835_Proc=claimRowData.Hx835_Claim_.ListProcs[i];
				if(hx835_Proc.ListProcAdjustments.Count==0) {
					continue;
				}
				for(int j=0;j<hx835_Proc.ListProcAdjustments.Count;j++) {
					Hx835_Adj hx835_Adj=hx835_Proc.ListProcAdjustments[j];
					GridRow row=new GridRow();
					row.Cells.Add((procCount).ToString());
					row.Cells.Add(hx835_Proc.ProcCodeBilled);
					row.Cells.Add(hx835_Adj.AdjustRemarks);
					row.Cells.Add(hx835_Adj.ReasonDescript);
					row.Cells.Add(hx835_Adj.GetAmountShown());
					gridClaimProcedureAdjustments.ListGridRows.Add(row);
				}
				procCount++;
			}
			#endregion Fill rows
			gridClaimProcedureAdjustments.EndUpdate();
		}

		///<summary>Holds data for the rows of the ERA grid.</summary>
		private class EraRowData {
			public Etrans835 Etrans835ForRow;
			public Etrans EtransForRow;

			///<summary></summary>
			public EraRowData(Etrans835 etrans835,Etrans etrans) {
				Etrans835ForRow=etrans835;
				EtransForRow=etrans;
			}
		}

		///<summary>Holds data for the rows of the Claims grid.</summary>
		private class ClaimRowData {
			public Hx835_Claim Hx835_Claim_;
			///<summary>Hx835_Claim.MayBeProcessed. A payment in the claim is enough for the next insurance's claims, also when this ERA is not shown as entered.</summary>
			public bool MayBeProcessed;
			public string ToolTipNotEntered="";
			public List<Hx835_ShortClaimProc> ListHx835_ShortClaimProcsForUnsentClaims=new List<Hx835_ShortClaimProc>();
			public Hx835_ShortClaim Hx835_ShortClaim_;

			///<summary></summary>
			public ClaimRowData(Hx835_Claim hx835_Claim,bool mayBeProcessed,Hx835_ShortClaim hx835_ShortClaim,List<Hx835_ShortClaimProc> listHx835_ShortClaimProcsForUnsentClaims) {
				Hx835_Claim_=hx835_Claim;
				MayBeProcessed=mayBeProcessed;
				Hx835_ShortClaim_=hx835_ShortClaim;
				ListHx835_ShortClaimProcsForUnsentClaims=listHx835_ShortClaimProcsForUnsentClaims;
			}
		}

		private void FormRpEraAutoProcessed_Shown(object sender,EventArgs e) {
			if(!_isOpeningTold) {
				OpenPmsDentalBusiness.Api.ReportsArea.ReportOpenings.Enter(EnumPermType.InsPayCreate,"Window 'ERA's Automatically Processed' opened.");
			}
		}

	}
}