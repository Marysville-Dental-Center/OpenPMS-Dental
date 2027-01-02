using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDental.UI;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace OpenPmsDental {
	public partial class FormEtrans835Edit:FormODBase {
		public string TranSetId835;
		///<summary>Must be set before the form is shown.</summary>
		public Etrans EtransCur;
		///<summary>Must be set before the form is shown.  The message text for EtransCur.</summary>
		public string MessageText835;
		private MessageShown _messageShown;
		private X835 _x835;
		private static FormEtrans835Edit _formEtrans835Edit=null;
		private ContextMenuStrip _contextMenuClaimDetails=new ContextMenuStrip();
		///<summary>List of all claimProcs associated to the attached claims.</summary>
		private List<Hx835_ShortClaimProc> _listHx835_ShortClaimProcs;
		///<summary>List of all attaches associated to the Hx835_Claim in Claims Paid grid, even if associated to another etrans ordered by DateTimeEntry.
		///Also contains SplitClaim attaches so that we can query for the associated claimProcs via the attach.ClaimNum.
		///Used to identify processed ERAs.</summary>
		private List<Etrans835Attach> _listEtrans835Attaches; 
		///<summary>What is said of the claims, and whether there is something to finalize, by the rows that are on them now (EraTypedBefore).</summary>
		private EraClaimsNow _eraClaimsNow=new EraClaimsNow();
		private System.Windows.Forms.Label _labelNothingToFinalize;
		private long _preLoadedPrintPreviewClaimNum;
		private bool _hasPrintPreviewOnLoad=false;
		///<summary>The ERA was deleted here: closing writes nothing more about it.</summary>
		private bool _isEraDeleted;
		///<summary>READS-DEPOSITS: read through the OpenPMS API, the patient of the claim that somebody picked (ClaimSelectionHelper): number and name.</summary>
		private Patient _patientPicked;
		///<summary>B-ERA: the columns of gridClaimDetails, from Display Fields (category ERA). Set in FillClaimDetails.</summary>
		private List<DisplayField> _listDisplayFieldsClaimPaid=new List<DisplayField>();

		///<summary>Set printPreviewClaimNum to a print preview a specific claim on this ERA after loading.
		///If the claimNum is not found on this ERA then all claims will preview.</summary>
		public FormEtrans835Edit(long printPreviewClaimNum=0) {
			InitializeComponent();
			InitializeLayoutManager();
			Lan.F(this);
			_preLoadedPrintPreviewClaimNum=printPreviewClaimNum;
		}

		private void FormEtrans835Edit_Load(object sender,EventArgs e) {
			if(_formEtrans835Edit!=null && !_formEtrans835Edit.IsDisposed) {
				if(!MsgBox.Show(this,MsgBoxButtons.OKCancel,"Opening another ERA will close the current ERA you already have open.  Continue?")) {
					//Form already exists and user wants to keep current instance.
					TranSetId835=_formEtrans835Edit.TranSetId835;
					EtransCur=_formEtrans835Edit.EtransCur;
					MessageText835=_formEtrans835Edit.MessageText835;
				}
				_formEtrans835Edit.Close();//Always close old form and open new form, so the new copy will come to front, since BringToFront() does not always work.
			}
			_formEtrans835Edit=this;//Set the static variable to this form because we're always going to show this form even if they're viewing old information.
			if(Reads_Open()) {
				return;
			}
			List<Etrans835Attach> listEtrans835Attaches=Etrans835Attaches.GetForEtrans(EtransCur.EtransNum);
			_x835=new X835(EtransCur,MessageText835,TranSetId835,listEtrans835Attaches);
			RefreshFromDb();
			FillWindow();
		}

		///<summary>The rest of Load: the window from _x835.</summary>
		private void FillWindow() {
			UI.NoticeStrip.Show(LayoutManager,gridClaimDetails,"labelNotRead",EraNotRead.GetTextEra(_x835));
			FillAll();
			List<ToolStripMenuItem> listMenuItems=new List<ToolStripMenuItem>();
			listMenuItems.Add(new ToolStripMenuItem(Lan.g(this,"Go to Account"),null,new EventHandler(gridClaimDetails_RightClickHelper)));
			listMenuItems.Add(new ToolStripMenuItem(Lan.g(this,"Add Tracking Status"),null,new EventHandler(gridClaimDetails_RightClickHelper)));//Enabled by default
			_contextMenuClaimDetails.Items.AddRange(listMenuItems.ToArray());
			gridClaimDetails.ContextMenuStrip=_contextMenuClaimDetails;
			gridClaimDetails.DoAddGridItemsToContextMenuStrip=true;
			gridClaimDetails.AllowSortingByColumn=true;
			gridClaimDetails.FuncGetCellToolTip=GetRecdToolTip;
		}
		
		private void FormEtrans835Edit_Shown(object sender,EventArgs e) {
			if(_hasPrintPreviewOnLoad && !_isPrintPreviewShown) {
				_isPrintPreviewShown=true;
				//This way the form will fully load visually before showing the print preview.
				EtransL.PrintPreview835(_x835,_preLoadedPrintPreviewClaimNum);
				OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.EnterOwn(() => SecurityLogs.MakeLogEntry(EnumPermType.InsPayCreate,0,"ERA EOB window opened for "+RecordReferenceText.Of(RecordKind.Era,EtransCur.EtransNum)+", Carrier: "+_x835.PayerName+", Amount: "+EraShown.PaymentForLog(_x835)+", Date: "+EtransCur.DateTimeTrans+"."));
			}
		}

		private void RefreshFromDb() {
			if(IsReadThroughApi) {
				Reads_AskAnew();
				return;
			}
			_x835.RefreshAttachesAndClaimProcsFromDb(out _listEtrans835Attaches,out _listHx835_ShortClaimProcs);
			_eraClaimsNow=EraTypedBefore.Read(_x835,x => x.IsProcessed(_listHx835_ShortClaimProcs,_listEtrans835Attaches),_listEtrans835Attaches);
			ShowNothingToFinalize();
		}

		private void FormEtrans835Edit_Resize(object sender,EventArgs e) {
			//This funciton is called before FormEtrans835Edit_Load() when using ShowDialog(). Therefore, x835 is null the first time FormEtrans835Edit_Resize() is called.
			if(_x835==null) {
				return;
			}
			gridProviderAdjustments.Width=butSave.Right-gridProviderAdjustments.Left;
			FillProviderAdjustmentDetails();//Because the grid columns change size depending on the form size.
			gridClaimDetails.Width=gridProviderAdjustments.Width;
			gridClaimDetails.Height=labelPaymentAmount.Top-5-gridClaimDetails.Top;
			FillClaimDetails();//Because the grid columns change size depending on the form size.
		}

		///<summary>Reads the X12 835 text in the MessageText variable and displays the information in this form.</summary>
		private void FillAll() {
			//*835 has 3 parts: Table 1 (header), Table 2 (claim level details, one CLP segment for each claim), and Table 3 (PLB: provider/check level details).
			FillHeader();//Table 1
			FillClaimDetails();//Table 2
			FillProviderAdjustmentDetails();//Table 3
			FillFooter();
			//The following concepts should each be addressed as development progresses.
			//*837 CLM01 -> 835 CLP01 (even for split claims)
			//*Advance payments (pg. 23): in PLB segment with adjustment reason code PI.  Can be yearly or monthly.  We need to find a way to pull provider level adjustments into a deposit.
			//*Bundled procs (pg. 27): have the original proc listed in SV06. Use Line Item Control Number to identify the original proc line.
			//*Predetermination (pg. 28): Identified by claim status code 25 in CLP02. Claim adjustment reason code is 101.
			//*Claim reversals (pg. 30): Identified by code 22 in CLP02. The original claim adjustment codes can be found in CAS01 to negate the original claim.
			//Use CLP07 to identify the original claim, or if different, get the original ref num from REF02 of 2040REF*F8.
			//*Interest and Prompt Payment Discounts (pg. 31): Located in AMT segments with qualifiers I (interest) and D8 (discount). Found at claim and provider/check level.
			//Not part of AR, but part of deposit. Handle this situation by using claimprocs with 2 new status, one for interest and one for discount? Would allow reports, deposits, and claim checks to work as is.
			//*Capitation and related payments or adjustments (pg. 34 & 52): Not many of our customers use capitation, so this will probably be our last concern.
			//*Claim splits (pg. 36): MIA or MOA segments will exist to indicate the claim was split.
			//*Service Line Splits (pg. 42): LQ segment with LQ01=HE and LQ02=N123 indicate the procedure was split.
		}

		///<summary>Reads the X12 835 text in the MessageText variable and displays the information from Table 1 (Header).</summary>
		private void FillHeader() {
			//Payer information
			textPayerName.Text=_x835.PayerName;
			textPayerID.Text=_x835.PayerId;
			textPayerAddress1.Text=_x835.PayerAddress;
			textPayerCity.Text=_x835.PayerCity;
			textPayerState.Text=_x835.PayerState;
			textPayerZip.Text=_x835.PayerZip;
			textPayerContactInfo.Text=_x835.GetPayerContactInfo();
			//Payee information
			textPayeeName.Text=_x835.PayeeName;
			labelPayeeIdType.Text=Lan.g(this,"Payee")+" "+_x835.PayeeIdType;
			textPayeeID.Text=_x835.PayeeId;
			//Payment information
			textTransHandlingDesc.Text=_x835.TransactionHandlingDescript;
			textPaymentMethod.Text=_x835.PayMethodDescript;
			textPaymentAmount.Text=EraShown.Payment(_x835);
			if(!_x835.IsCredit && textPaymentAmount.Text!="") {
				textPaymentAmount.Text="-"+textPaymentAmount.Text;
			}
			textAcctNumEndingIn.Text=_x835.AccountNumReceiving;
			if(_x835.DateEffective.Year>1880) {
				textDateEffective.Text=_x835.DateEffective.ToShortDateString();
			}
			textCheckNumOrRefNum.Text=_x835.TransRefNum;
			textNote.Text=EtransCur.Note;
			_eraNoteBegun.Take(EtransCur.Note);
		}

		///<summary>Reads the X12 835 text in the MessageText variable and displays the information from Table 2 (Detail).</summary>
		private void FillClaimDetails() {
			//The claims stay in the order that they are shown in: somebody may have sorted them, and a row that was chosen before stays the same claim.
			List<int> listClpSegmentIndicesShown=gridClaimDetails.ListGridRows.Select(x => ((Hx835_Claim)x.Tag).ClpSegmentIndex).ToList();
			gridClaimDetails.BeginUpdate();
			gridClaimDetails.Columns.Clear();
			//B-ERA (25.3.78/25.4): the columns come from Setup, Display Fields, category ERA. The default list is the 24.3 set; Recd and Patient are
			//always present. Cells are filled by internal name in SetClaimDetailRows.
			_listDisplayFieldsClaimPaid=DisplayFields.GetForEraClaimPaidGrid();
			int widthSum=0;
			for(int i=0;i<_listDisplayFieldsClaimPaid.Count;i++) {
				DisplayField displayField=_listDisplayFieldsClaimPaid[i];
				string header=displayField.Description;
				if(string.IsNullOrWhiteSpace(header)) {
					header=Lan.g(this,DisplayFields.EraClaimPaid.GetDefaultHeader(displayField.InternalName));
				}
				//Wide enough for each word of the heading. The office's stored width stays as it is.
				GridColumn col=new GridColumn(header,Math.Max(displayField.ColumnWidth,gridClaimDetails.GetWidthHeading(header)),DisplayFields.EraClaimPaid.GetAlignment(displayField.InternalName));
				col.IsWidthDynamic=DisplayFields.EraClaimPaid.IsWidthDynamic(displayField.InternalName);
				gridClaimDetails.Columns.Add(col);
				widthSum+=col.ColWidth;
			}
			gridClaimDetails.NoteSpanStop=gridClaimDetails.Columns.Count-1;//EraClaimsNow.DictionaryNotes
			//When the office's columns are wider than the grid, scroll sideways instead of squeezing the free-width columns.
			gridClaimDetails.HScrollVisible=LayoutManager.Scale(widthSum)>gridClaimDetails.Width;
			gridClaimDetails.ListGridRows.Clear();
			List<int> listMatchedRowIndices=new List<int>();
			List<Hx835_Claim> listHx835_ClaimsPaid=_x835.ListClaimsPaid.OrderBy(x => listClpSegmentIndicesShown.IndexOf(x.ClpSegmentIndex)).ToList();
			for(int i=0;i<listHx835_ClaimsPaid.Count;i++) {
				Hx835_Claim hx835_Claim=listHx835_ClaimsPaid[i];
				GridRow row=new GridRow();
				List<GridRow> listRows=new List<GridRow>();
				listRows.Add(row);
				List<Hx835_Claim> listHx835_Claims=new List<Hx835_Claim>();
				listHx835_Claims.Add(hx835_Claim);
				SetClaimDetailRows(listRows, listHx835_Claims);
				gridClaimDetails.ListGridRows.Add(row);
				if(!_hasPrintPreviewOnLoad//Only show print prevew once.
					&& hx835_Claim.ClaimNum!=0 && hx835_Claim.ClaimNum==_preLoadedPrintPreviewClaimNum)//Specific claim num provided for auto selecting and print preview.
				{
					listMatchedRowIndices.Add(i);
				}
			}
			gridClaimDetails.EndUpdate();
			if(listMatchedRowIndices.Count>0) {
				_hasPrintPreviewOnLoad=true;
				listMatchedRowIndices.ForEach(x => gridClaimDetails.SetSelected(x,setValue:true));
			}
		}
		
		///<summary>ListRows and ListClaimsPaid must be 1:1 and in the same order.</summary>
		private void SetClaimDetailRows(List<GridRow> listRows,List<Hx835_Claim> listHx835_ClaimsPaid,bool isRefreshNeeded=false) {
			if(isRefreshNeeded) {
				RefreshFromDb();
			}
			for(int i=0;i<listRows.Count;i++) {
				UI.GridRow row=listRows[i];
				Hx835_Claim hx835_Claim=listHx835_ClaimsPaid[i];
				row.Tag=hx835_Claim;
				row.Cells.Clear();
				string claimStatus="";
				if(hx835_Claim.IsProcessed(_listHx835_ShortClaimProcs,_listEtrans835Attaches)) {
					claimStatus="X";
				}
				else if(hx835_Claim.IsAttachedToClaim && hx835_Claim.ClaimNum==0) {
					claimStatus="N/A";//User detached claim manually.
				}
				//B-ERA: one cell per Display Fields column, in the office's order (see FillClaimDetails).
				for(int j=0;j<_listDisplayFieldsClaimPaid.Count;j++) {
					row.Cells.Add(new UI.GridCell(DisplayFields.EraClaimPaid.GetCellText(_listDisplayFieldsClaimPaid[j].InternalName,hx835_Claim,claimStatus)));
				}
				row.Note=_eraClaimsNow.DictionaryNotes.TryGetValue(hx835_Claim.ClpSegmentIndex,out string note) ? note : X835.GetTextNotMatched(hx835_Claim);
			}
		}

		///<summary>Finalize Payment is closed while it would make an empty payment, with the reason above it.</summary>
		private void ShowNothingToFinalize() {
			butBatch.Enabled=!_eraClaimsNow.IsNothingToFinalize;
			if(_labelNothingToFinalize==null) {
				if(butBatch.Enabled) {
					return;
				}
				int top=butDetachClaim.Top-LayoutManager.Scale(3);
				int left=buttonFindClaimMatch.Right+LayoutManager.Scale(8);
				_labelNothingToFinalize=new System.Windows.Forms.Label { Name="labelNothingToFinalize",Font=butBatch.Font,Text=Lan.g("X835",Etranss.TextFinalizedAlready),TextAlign=System.Drawing.ContentAlignment.BottomLeft,UseMnemonic=false,Anchor=AnchorStyles.Bottom | AnchorStyles.Left,
					Bounds=new System.Drawing.Rectangle(left,top,labelPaymentAmount.Left-LayoutManager.Scale(4)-left,butBatch.Top-LayoutManager.Scale(2)-top) };
				LayoutManager.Add(_labelNothingToFinalize,butBatch.Parent);
			}
			_labelNothingToFinalize.Visible=!butBatch.Enabled;
		}

		///<summary>B-ERA: the index of the Recd column in gridClaimDetails. Recd is always in the grid, but the office can move it.</summary>
		private int GetIndexColRecd() {
			int index=_listDisplayFieldsClaimPaid.FindIndex(x => x.InternalName==DisplayFields.EraClaimPaid.Recd);
			return Math.Max(index,0);
		}

		///<summary>Why a claim with a payment is not marked in Recd. Asked as the mouse moves, and works with what the grid was filled from.</summary>
		private string GetRecdToolTip(GridRow gridRow,int idxCol) {
			if(idxCol!=GetIndexColRecd() || gridRow.Cells[idxCol].Text!="" || !((Hx835_Claim)gridRow.Tag).MayBeProcessed(_listHx835_ShortClaimProcs,_listEtrans835Attaches)) {
				return "";
			}
			EraMissing eraMissing=EraAmountMissing.Get((Hx835_Claim)gridRow.Tag,_listHx835_ShortClaimProcs,_listEtrans835Attaches);
			return eraMissing.IsOpen ? EraAmountMissing.GetText(eraMissing) : EraUnlinkedPayments.GetToolTipNotEntered((Hx835_Claim)gridRow.Tag);
		}

		/// <summary>Runs aging for all families for patient's on claims attached to payment</summary>
		private void RunAgingForClaims() {
			List<long> listPatNumsOnClaims = IsReadThroughApi ? Reads_GetPatNums()
				: Claims.GetClaimsFromClaimNums(_listEtrans835Attaches.Select(x => x.ClaimNum).ToList()).Select(x => x.PatNum).ToList();
			List<long> listGuarantors = Patients.GetGuarantorsForPatNums(listPatNumsOnClaims);
			//looping through guarNums 1 at a time to avoid using the famaging table, otherwise we would need to check/set the AgingBeginDateTime pref and signal other instances
			if(StatementRunL.IsApiWay()) {
				StatementRunL.UpdateAging(this,listGuarantors);//SP-STMT: updateFamiliesAging through the OpenPMS API, all at once.
				return;
			}
			for(int i=0;i<listGuarantors.Count;i++) {
				Ledgers.ComputeAging(listGuarantors[i],DateTime.Today);
			}
		}

		///<summary>Reads the X12 835 text in the MessageText variable and displays the information from Table 3 (Summary).</summary>
		private void FillProviderAdjustmentDetails() {
			if(_x835.ListProvAdjustments.Count==0) {
				gridProviderAdjustments.Title="Provider Adjustments (None Reported)";
			}
			else {
				gridProviderAdjustments.Title="Provider Adjustments";
			}
			const int colWidthNPI=88;
			const int colWidthFiscalPeriod=80;
			const int colWidthReasonCode=90;
			const int colWidthRefIdent=80;
			const int colWidthAmount=80;
			gridProviderAdjustments.BeginUpdate();
			gridProviderAdjustments.Columns.Clear();
			gridProviderAdjustments.Columns.Add(new GridColumn("NPI",colWidthNPI,HorizontalAlignment.Center));
			gridProviderAdjustments.Columns.Add(new GridColumn("FiscalPeriod",colWidthFiscalPeriod,HorizontalAlignment.Center));
			gridProviderAdjustments.Columns.Add(new GridColumn("Reason",100,HorizontalAlignment.Left) { IsWidthDynamic=true });
			gridProviderAdjustments.Columns.Add(new GridColumn("ReasonCode",colWidthReasonCode,HorizontalAlignment.Center));
			gridProviderAdjustments.Columns.Add(new GridColumn("RefIdent",colWidthRefIdent,HorizontalAlignment.Center));			
			gridProviderAdjustments.Columns.Add(new GridColumn("AdjAmt",colWidthAmount,HorizontalAlignment.Right));
			gridProviderAdjustments.EndUpdate();
			gridProviderAdjustments.BeginUpdate();
			gridProviderAdjustments.ListGridRows.Clear();
			for(int i=0;i<_x835.ListProvAdjustments.Count;i++) {
				Hx835_ProvAdj hx835_ProvAdj=_x835.ListProvAdjustments[i];
				GridRow row=new GridRow();
				row.Tag=hx835_ProvAdj;
				row.Cells.Add(new GridCell(hx835_ProvAdj.Npi));//NPI
				row.Cells.Add(new GridCell(hx835_ProvAdj.GetFiscalPeriodShown()));//FiscalPeriod
				row.Cells.Add(new GridCell(hx835_ProvAdj.ReasonCodeDescript));//Reason
				row.Cells.Add(new GridCell(hx835_ProvAdj.ReasonCode));//ReasonCode
				row.Cells.Add(new GridCell(hx835_ProvAdj.RefIdentification));//RefIdent
				row.Cells.Add(new GridCell(hx835_ProvAdj.GetAmountShown()));//AdjAmt
				gridProviderAdjustments.ListGridRows.Add(row);
			}
			gridProviderAdjustments.EndUpdate();
		}

		private void FillFooter() {
			textClaimInsPaidSum.Text=EraShown.InsPaidSum(_x835);
			textProjAdjAmtSum.Text=EraShown.ProvAdjustmentSum(_x835);
			textPayAmountCalc.Text=EraShown.PaymentCalc(_x835);
		}

		private void butRawMessage_Click(object sender,EventArgs e) {
			if(IsReadThroughApi && string.IsNullOrEmpty(MessageText835)) {
				MessageText835=EraL.GetMessageText(EtransCur);
				if(MessageText835==null) {
					return;
				}
			}
			long etransMessageTextNum=EtransCur.EtransMessageTextNum;
			//The persons of its claims (Etranss.GetPersons), also of the message's other payments; the API masks their values itself.
			_messageShown??=new MessageShown(MessageText835,IsReadThroughApi ? null : EtransCur,funcReadForPrint:IsReadThroughApi ? () => OpenPmsDentalBusiness.Api.ClaimsArea.EraReads.ReadMessageText(etransMessageTextNum,isForPrint:true) : (Func<string>)null,
				isAsItCame:IsReadThroughApi);
			_messageShown.Open(this,isModal:false);//This window is just used to display information.
		}

		private void gridProviderAdjustments_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Hx835_ProvAdj hx835_ProvAdj=(Hx835_ProvAdj)gridProviderAdjustments.ListGridRows[e.Row].Tag;
			MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(
				hx835_ProvAdj.Npi+"\r\n"
				+hx835_ProvAdj.GetFiscalPeriodShown()+"\r\n"
				+hx835_ProvAdj.ReasonCode+" "+hx835_ProvAdj.ReasonCodeDescript+"\r\n"
				+hx835_ProvAdj.RefIdentification+"\r\n"
				+hx835_ProvAdj.GetAmountShown());
			msgBoxCopyPaste.Show(this);//This window is just used to display information.
		}

		private void gridClaimDetails_CellDoubleClick(object sender,ODGridClickEventArgs e) {
			Hx835_Claim hx835_Claim=(Hx835_Claim)gridClaimDetails.ListGridRows[e.Row].Tag;
			Claim claim=GetClaimMatched(hx835_Claim);
			bool isAttachNeeded=(!hx835_Claim.IsAttachedToClaim);
			string claimIdentifierPicked=null;//CLAIMS-MOVE-6 follow-up (G16): goes with the match when served
			if(claim==null) {//Not found in db.
				claim=ClaimSelectionHelper(hx835_Claim);
				if(claim!=null) {//A claim was selected.
					isAttachNeeded=true;//Hard attach selected claim to db claim, since user manually picked matching claim.
					claimIdentifierPicked=GetClaimIdentifierPicked(hx835_Claim);
				}
			}
			if(claim==null) {//Claim not found and user did not select one.
				return;
			}
			//From this point on claim is not null.
			bool isMatchKnown=hx835_Claim.ClaimNum==claim.ClaimNum && hx835_Claim.StateOfApi?.Claim?.ClaimNum==claim.ClaimNum;
			Patient patient=isMatchKnown ? hx835_Claim.StateOfApi.Patient : IsReadThroughApi ? _patientPicked : Patients.GetPat(claim.PatNum);
			if(patient==null) {
				MsgBox.Show(this,Claims.MESSAGE_PATIENT_GONE);
				return;
			}
			bool doesPatientNameMatch=isMatchKnown ? !hx835_Claim.StateOfApi.DoNamesDiffer : hx835_Claim.DoesPatientNameMatch(patient);
			if(!doesPatientNameMatch) {
				MsgBox.Show(this,"A matching claim was found, but the patient name the carrier sent does not match the patient on the claim.");
			}
			bool isReadOnly=true;
			//CLAIMS-MOVE-12 (F10): with the claims area served, a refused match is shown in the API's words and the window stays as it was.
			if(!RunEraClaimWrite(() => Etrans835Attaches.CreateForClaim(_x835,hx835_Claim,claim.ClaimNum,isAttachNeeded,_listEtrans835Attaches,claimIdentifierPicked:claimIdentifierPicked),
				hx835_Claim,"attachEraClaim"))
			{
				return;
			}
			if(hx835_Claim.IsSplitClaim) {
				//Sync ClaimNum for all split claims in the same group, based on user selection.
				List<Hx835_Claim> listHx835_ClaimsOtherNotDetachedSplit=hx835_Claim.GetOtherNotDetachedSplitClaims();
				for(int i=0;i<listHx835_ClaimsOtherNotDetachedSplit.Count;i++) {
					Hx835_Claim hx835_ClaimSplit=listHx835_ClaimsOtherNotDetachedSplit[i];
					//One that is matched with this claim already is not matched again: the claims that were split off from it would lose their place on the ERA.
					bool isAttachNeededSplit=isAttachNeeded && !(hx835_ClaimSplit.IsAttachedToClaim && hx835_ClaimSplit.ClaimNum==claim.ClaimNum);
					if(!RunEraClaimWrite(() => Etrans835Attaches.CreateForClaim(_x835,hx835_ClaimSplit,claim.ClaimNum,isAttachNeededSplit,_listEtrans835Attaches),
						hx835_ClaimSplit,"attachEraClaim"))
					{
						FillClaimDetailsFromDb();//CLAIMS-MOVE-12 (F10): stopped at the first refusal; the matches made before it are kept.
						return;
					}
				}
			}
			if(IsReadThroughApi && !isMatchKnown && !Reads_WaitForNow()) {//what is entered on the claim that was picked
				return;
			}
			bool isProcessed=hx835_Claim.IsProcessed(_listHx835_ShortClaimProcs,_listEtrans835Attaches);
			//The rest belongs on another claim: the payment window would enter the same lines on this one again.
			bool isPartEntered=!isProcessed && hx835_Claim.StateOfApi?.EnterRestIn!=OpenPmsDentalBusiness.Api.ClaimsArea.TypedPayments.InPaymentWindow
				&& EraClaimProcLinks.IsEnteredFromEraClaim(hx835_Claim,_listHx835_ShortClaimProcs,_listEtrans835Attaches);
			if(isPartEntered) {
				MessageBox.Show(this,EraAmountMissing.GetText(EraAmountMissing.Get(hx835_Claim,_listHx835_ShortClaimProcs,_listEtrans835Attaches),
					isPaidBeforeKnown:hx835_Claim.StateOfApi?.IsPaidBeforeKnown==true));
			}
			if(isProcessed) {
				decimal amountOnNoClaim=GetOnNoClaim(hx835_Claim);
				if(amountOnNoClaim>0) {
					MessageBox.Show(this,EraTypedBefore.GetTextEnterRest(hx835_Claim,amountOnNoClaim));
				}
			}
			if(isProcessed || isPartEntered) {
				//If the claim is already received, then we do not allow the user to enter payments.
				//The user can edit the claim to change the status from received if they wish to enter the payments again.
				if(Security.IsAuthorized(EnumPermType.ClaimView)) {
					using FormClaimEdit formClaimEdit=ClaimEditL.TryMake(this,claim.ClaimNum);
					formClaimEdit?.ShowDialog();//Modal, because the user could edit information in this window.
				}
				isReadOnly=false;
			}
			else if(Security.IsAuthorized(EnumPermType.InsPayCreate)) {//Claim found and is not received.  Date not checked here, but it will be checked when actually creating the check.
				List<ClaimProc> listClaimProcsForClaim=IsReadThroughApi ? new List<ClaimProc>() : ClaimProcs.RefreshForClaim(claim.ClaimNum);
				EtransL.ImportEraClaimData(_x835,hx835_Claim,claim,patient,listClaimProcsForClaim);
				RefreshFromDb();//ClaimProcs could have been split, need to refresh both claimProc list and attaches.
				isReadOnly=false;
			}
			if(isReadOnly) {
				FormEtrans835ClaimEdit formEtrans835ClaimEdit=new FormEtrans835ClaimEdit(_x835,hx835_Claim);
				formEtrans835ClaimEdit.Show(this);//This window is just used to display information.
			}
			if(!gridClaimDetails.IsDisposed) {//Not sure how the grid is sometimes disposed, perhaps because of it being non-modal.
				//Refresh the claim detail row in case something changed above.
				gridClaimDetails.BeginUpdate();
				List<GridRow> listRows=new List<GridRow>();
				listRows.Add(gridClaimDetails.ListGridRows[e.Row]);//Row associated to claimPaid
				if(hx835_Claim.IsSplitClaim) {//Need to update multiple rows.
					List<Hx835_Claim> listHx835_ClaimsSplit=hx835_Claim.GetOtherNotDetachedSplitClaims();
					List<GridRow> listRowsAdditional=gridClaimDetails.ListGridRows
						.Where(x =>
							x!=gridClaimDetails.ListGridRows[e.Row]
							&& listHx835_ClaimsSplit.Contains((Hx835_Claim)x.Tag)
						).ToList();
					listRows.AddRange(listRowsAdditional);
				}
				SetClaimDetailRows(listRows,listRows.Select(x => (Hx835_Claim)x.Tag ).ToList(),isRefreshNeeded:true);
				gridClaimDetails.EndUpdate();
			}
		}

		///<summary>Of one claim, as it is now: it may have been matched a moment ago. 0 as well when it can't be read.</summary>
		private decimal GetOnNoClaim(Hx835_Claim hx835_Claim) {
			Dictionary<int,decimal> dictionaryOnNoClaim=new Dictionary<int,decimal>();
			try {
				ClaimL.RunWaiting(Lan.g(this,"Reading the claim..."),true,null,() => dictionaryOnNoClaim=EraTypedBefore.ReadOnNoClaim(_x835,new List<Hx835_Claim> { hx835_Claim },_listEtrans835Attaches));
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("ERA: it is not known whether money of it is on no claim: "+ex.ToLogLine());
			}
			return dictionaryOnNoClaim.TryGetValue(hx835_Claim.ClpSegmentIndex,out decimal amount) ? amount : 0;
		}

		///<summary>If given claim!=null, attempts to open the patient select and claim select windows.
		///Sets isAttachNeeded to true if user went through full patient and claim selection logic, claim was not null when provided.
		///Returns false if user does not select a claim.</summary>
		private Claim ClaimSelectionHelper(Hx835_Claim hx835_ClaimPaid) {
			long selectedPatNum=0;
			if(!IsReadThroughApi) {//else the OpenPMS API looks for the patient, with the claims
				PtTableSearchParams ptTableSearchParams=new PtTableSearchParams(doLimit:false,hx835_ClaimPaid.PatientName.Lname,hx835_ClaimPaid.PatientName.Fname,"","",hideInactive:false,
					"","","","","",0,guarOnly:false,showArchived:false,DateTime.MinValue,0,"","","","","","");
				ptTableSearchParams.RowsMax=2;//only whether it is one patient
				DataTable tablePts=Patients.GetPtDataTable(ptTableSearchParams);//Mimics FormPatientSelect.cs
				if(tablePts.Rows.Count==1) {
					selectedPatNum=PIn.Long(tablePts.Rows[0]["PatNum"].ToString());
				}
			}
			using FormEtrans835ClaimSelect formEtrans835ClaimSelect=new FormEtrans835ClaimSelect(selectedPatNum,hx835_ClaimPaid);
			formEtrans835ClaimSelect.ShowDialog();
			if(formEtrans835ClaimSelect.DialogResult!=DialogResult.OK) {
				return null;
			}
			_patientPicked=formEtrans835ClaimSelect.PatientShown;
			Claim claim=formEtrans835ClaimSelect.ClaimSelected; //Set claim so below we can act if a claim was already linked.
			if(!String.IsNullOrEmpty(hx835_ClaimPaid.ClaimTrackingNumber) && hx835_ClaimPaid.ClaimTrackingNumber!="0") {//Claim was not printed, it is an eclaim.
				claim.ClaimIdentifier=hx835_ClaimPaid.ClaimTrackingNumber;//Already checked DOS and ClaimFee, update claim identifier to link claims.
				Claims.UpdateClaimIdentifier(claim.ClaimNum,claim.ClaimIdentifier);//Update DB
			}
			return claim;
		}

		///<summary>Click method used by all gridClaimDetails right click options.</summary>
		private void gridClaimDetails_RightClickHelper(object sender,EventArgs e) {
			int index=gridClaimDetails.GetSelectedIndex();
			if(index==-1) {//Should not happen, menu item is only enabled when exactly 1 row is selected.
				return;
			}
			Hx835_Claim hx835_Claim=(Hx835_Claim)gridClaimDetails.ListGridRows[index].Tag;
			int idxMenuItem=_contextMenuClaimDetails.Items.IndexOf((ToolStripMenuItem)sender);//sender is the selected menuItem
#region Go To Account
			if(idxMenuItem==0) {
				EtransL.GoToAccountForHx835_Claim(hx835_Claim);
			}
#endregion
#region Add Tracking Status
			else if(idxMenuItem==1) {				
				Claim claim=GetClaimMatched(hx835_Claim);
				bool isAttachNeeded=(!hx835_Claim.IsAttachedToClaim);
				string claimIdentifierPicked=null;//CLAIMS-MOVE-6 follow-up (G16)
				if(claim==null) {//Not found in db.
					claim=ClaimSelectionHelper(hx835_Claim);
					if(claim!=null) {//A claim was selected.
						isAttachNeeded=true;//Hard attach selected claim to db claim, since user manually picked matching claim.
						claimIdentifierPicked=GetClaimIdentifierPicked(hx835_Claim);
					}
				}
				if(claim==null) {//Claim not found and user did not select one.
					return;
				}
				//CLAIMS-MOVE-12 (F10): with the claims area served, a refused match is shown in the API's words and nothing more is done.
				if(!RunEraClaimWrite(() => Etrans835Attaches.CreateForClaim(_x835,hx835_Claim,claim.ClaimNum,isAttachNeeded,_listEtrans835Attaches,claimIdentifierPicked:claimIdentifierPicked),
					hx835_Claim,"attachEraClaim"))
				{
					return;
				}
				if(FormClaimEdit.AddClaimCustomTracking(claim,hx835_Claim.GetRemarks())) {//A tracking status was chosen and the tracking status contains an error code.
					List<int> listIndices=new List<int>();
					listIndices.Add(index);
					DetachClaimHelper(listIndices);//Detach claim from ERA for convenience.
				}
				FillClaimDetails();
			}
#endregion
		}

		private void butDetachClaim_Click(object sender,EventArgs e) {
			if(gridClaimDetails.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Please select a claim from the claims paid grid and try again.");
				return;
			}
			List<Hx835_Claim> listHx835_ClaimsSelected=gridClaimDetails.SelectedTags<Hx835_Claim>();//See SetClaimDetailRows(...)
			listHx835_ClaimsSelected.RemoveAll(x => !x.IsAttachedToClaim || x.ClaimNum==0);//Limit to era claims that were attached to internal claim.
			List<Claim> listClaimsAttached=IsReadThroughApi ? listHx835_ClaimsSelected.Select(x => x.StateOfApi?.Claim).Where(x => x!=null).ToList() : _x835.RefreshClaims();
			List<Hx835_Claim> listHx835_ClaimsReceived=listHx835_ClaimsSelected.FindAll(x => listClaimsAttached.Any(y => y.ClaimNum==x.ClaimNum && y.ClaimStatus=="R"));
			StringBuilder stringBuilderWarnings=new StringBuilder();
			if(listHx835_ClaimsReceived.Count>0) {
				stringBuilderWarnings.AppendLine(Lan.g(this,"You have selected some claims which are already received."));
				stringBuilderWarnings.AppendLine(Lan.g(this,"Detaching these will not reverse any payment information."));
			}
			if(gridClaimDetails.SelectedIndices.Length>1) {
				stringBuilderWarnings.AppendLine(Lan.g(this,"All selected claims will be immediately detached from this ERA even if you click Cancel when you leave the ERA window."));
			}
			if(stringBuilderWarnings.Length>0) {
				stringBuilderWarnings.AppendLine(Lan.g(this,"Click OK to continue, or click Cancel to leave claims attached."));
				if(MessageBox.Show(this,stringBuilderWarnings.ToString(),"",MessageBoxButtons.OKCancel)!=DialogResult.OK) {
					return;
				}
			}
			DetachClaimHelper(gridClaimDetails.SelectedIndices.ToList());
		}

		private void DetachClaimHelper(List<int> listGridIndices) {
			gridClaimDetails.BeginUpdate();
			for(int i=0;i<listGridIndices.Count;i++) {
				GridRow row=gridClaimDetails.ListGridRows[listGridIndices[i]];
				Hx835_Claim hx835_Claim=(Hx835_Claim)row.Tag;
				//CLAIMS-MOVE-12 (F10): with the claims area served, stop at the first refusal (shown in the API's words); the rows detached before it are
				//kept, and the grid is filled again from the database.
				if(!RunEraClaimWrite(() => Etrans835Attaches.DetachEraClaim(hx835_Claim),hx835_Claim,"detachEraClaim")) {
					gridClaimDetails.EndUpdate();
					FillClaimDetailsFromDb();
					return;
				}
				List<GridRow> listRows=new List<GridRow>();
				listRows.Add(row);
				List<Hx835_Claim> listHx835_Claims=new List<Hx835_Claim>();
				listHx835_Claims.Add(hx835_Claim);
				SetClaimDetailRows(listRows,listHx835_Claims,isRefreshNeeded:true);
			}
			gridClaimDetails.EndUpdate();
		}

		private void buttonFindClaimMatch_Click(object sender,EventArgs e) {
			List<Hx835_Claim> listHx835_ClaimsDetached=gridClaimDetails
				.SelectedIndices
				.Select(x => (Hx835_Claim)gridClaimDetails.ListGridRows[x].Tag)
				.ToList();
			if(listHx835_ClaimsDetached.Any(x => x.IsAttachedToClaim && x.ClaimNum!=0)) {
				MsgBox.Show(this,"Only manually detached rows can be selected.");
				return;
			}
			if(listHx835_ClaimsDetached.Count==0) {
				MsgBox.Show(this,"Select at least one manually detached row and try again.");
				return;
			}
			List<long> listClaimNums;//Can be null.
			if(IsReadThroughApi) {
				listClaimNums=Reads_FindMatches(listHx835_ClaimsDetached);
				if(listClaimNums==null) {
					return;
				}
			}
			else {
				listClaimNums=Claims.GetClaimFromX12(_x835.GetClaimMatches(listHx835_ClaimsDetached));
			}
			if(listClaimNums!=null) {
				X835.SetClaimNumsFound(listClaimNums,listHx835_ClaimsDetached);//List are 1:1 and in same order
				for(int i=0;i<listHx835_ClaimsDetached.Count;i++) {
					Hx835_Claim hx835_ClaimDetached=listHx835_ClaimsDetached[i];
					long claimNumMatched=listClaimNums[i];
					if(IsReadThroughApi && claimNumMatched==0) {//it stays detached
						continue;
					}
					//CLAIMS-MOVE-12 (F10): with the claims area served, stop at the first refusal (shown in the API's words); the matches made before it
					//are kept, and the grid is filled again from the database.
					if(!RunEraClaimWrite(() => Etrans835Attaches.CreateForClaim(_x835,hx835_ClaimDetached,claimNumMatched,isNewAttachNeeded:true,_listEtrans835Attaches),
						hx835_ClaimDetached,"attachEraClaim"))
					{
						FillClaimDetailsFromDb();
						return;
					}
				}
				List<GridRow> listRows=gridClaimDetails.ListGridRows
					.Where(x =>
						listHx835_ClaimsDetached.Contains((Hx835_Claim)x.Tag)
					).ToList();
				gridClaimDetails.BeginUpdate();
				SetClaimDetailRows(listRows,listRows.Select(x => ((Hx835_Claim)x.Tag)).ToList(),isRefreshNeeded:true);
				gridClaimDetails.EndUpdate();
			}
			MsgBox.Show(this,"Done");
		}

		private void butClaimDetails_Click(object sender,EventArgs e) {
			if(gridClaimDetails.SelectedIndices.Length==0) {
				MsgBox.Show(this,"Choose a claim paid before viewing details.");
				return;
			}
			Hx835_Claim hx835_Claim=(Hx835_Claim)gridClaimDetails.ListGridRows[gridClaimDetails.SelectedIndices[0]].Tag;
			FormEtrans835ClaimEdit formEtrans835ClaimEdit=new FormEtrans835ClaimEdit(_x835,hx835_Claim);
			formEtrans835ClaimEdit.Show(this);//This window is just used to display information.
		}

		private void butPrint_Click(object sender,EventArgs e) {
			PrintClickHelper(isPreviewMode:false);
		}
		
		private void PrintClickHelper(bool isPreviewMode) {
			X835 x835=EraL.GetForPaper(_x835);
			if(x835==null) {
				return;
			}
			Sheet sheet=SheetUtil.CreateSheet(SheetDefs.GetInternalOrCustom(SheetInternalType.ERA));
			SheetParameter.GetParamByName(sheet.Parameters,"ERA").ParamValue=x835;//Required param
			SheetFiller.FillFields(sheet);
			SheetPrinting.PrintEra(sheet,x835,isPreviewMode);
		}

		private void butPreview_Click(object sender,EventArgs e) {
			PrintClickHelper(isPreviewMode:true);
		}

		///<summary>Attempt to automatically process all claims on the ERA and finalize the payment.</summary>
		private void butAutoProcess_Click(object sender,EventArgs e) {
			if(!Security.IsAuthorized(EnumPermType.InsPayCreate,MiscData.GetNowDateTime().Date)) {
				return;//The user does not have permission to create an insurance payment for today's date.
			}
			bool doAutoDeposit=PrefC.GetBool(PrefName.ShowAutoDeposit);
			if(doAutoDeposit && !Security.IsAuthorized(EnumPermType.DepositSlips,MiscData.GetNowDateTime().Date)) {
				return;//An auto deposit would be created and the user does not have permission to create deposits.
			}
			bool? isServedShown=IsClaimsAreaServedShown();
			if(isServedShown==null) {
				return;//CLAIMS-MOVE-12 (F13): the API owns the claims area and did not answer, as shown; nothing is written.
			}
			if(IsServed(isServedShown)) {//CLAIMS-MOVE-6 follow-up (G19): the status check, the log and the posting are autoProcessEra's
				AutoProcessRouted();
				return;
			}
			List<Hx835_ShortClaim> listHx835_ShortClaims=_x835.RefreshClaims().Select(x => new Hx835_ShortClaim(x)).ToList();
			X835Status x835Status=_x835.GetStatus(_x835.GetClaimDataList(listHx835_ShortClaims),_listHx835_ShortClaimProcs,_listEtrans835Attaches);
			if(!x835Status.In(X835Status.Unprocessed,X835Status.Partial,X835Status.NotFinalized)) {
				MsgBox.Show(this,"Only ERAs with a status of Unprocessed, Partial, or NotFinalized can be processed automatically.");
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.InsPayCreate,0,"ERA auto-process button clicked.");
			Cursor=Cursors.WaitCursor;
			EraAutomationResult eraAutomationResult=eraAutomationResult=Etranss.TryAutoProcessEraEob(_x835,_listEtrans835Attaches,isFullyAutomatic:false);
			RefreshFromDb();
			FillClaimDetails();
			List<EraAutomationResult> listEraAutomationResults=new List<EraAutomationResult>();
			listEraAutomationResults.Add(eraAutomationResult);
			string automationResultMessage=EraAutomationResult.CreateMessage(listEraAutomationResults,isForSingleEra:true);
			textNote.Text=EraAutomationResult.CreateEtransNote(eraAutomationResult.Status,textNote.Text,eraAutomationResult.CountProcessedClaimsWithNameMismatch,
				eraAutomationResult.ListAutoSplitNotes);//B-ERA: names the claims split automatically
			EtransCur.Note=textNote.Text;
			Etrans835 etrans835=Etrans835s.GetByEtransNums(EtransCur.EtransNum).FirstOrDefault();
			if(etrans835==null) {
				etrans835=new Etrans835();
				etrans835.EtransNum=EtransCur.EtransNum;
			}
			if(eraAutomationResult.Status==X835Status.Finalized) {
				Etrans835s.Upsert(etrans835,_x835,newAutoProcessedStatus:X835AutoProcessed.SemiAutoComplete);
				MessageBox.Show(automationResultMessage);
				DialogResult=DialogResult.OK;
				Close();//Update of EtransCur happens in FormClosing
			}
			else {
				Etrans835s.Upsert(etrans835,_x835,newAutoProcessedStatus:X835AutoProcessed.SemiAutoIncomplete);
				Etrans etransOld=EtransCur.Copy();
				Etranss.Update(EtransCur,etransOld);//Update so that note gets saved even if cancel is clicked.
				MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(automationResultMessage);
				msgBoxCopyPaste.Show();
			}
			Cursor=Cursors.Default;
		}

		///<summary>Since ERAs are only used in the United States, we do not need to translate any text shown to the user.</summary>
		private void butBatch_Click(object sender,EventArgs e) {
			if(gridClaimDetails.ListGridRows.Count==0) {
				return;
			}
			Cursor=Cursors.WaitCursor;
			//CLAIMS-MOVE-6 follow-up (G17): with the claims area served, finalizeEraPayment with Partial makes the payment the windows finish.
			bool? isServedShown=IsClaimsAreaServedShown();
			if(isServedShown==null) {//CLAIMS-MOVE-12 (F13): the API owns the claims area and did not answer, as shown; one message, nothing written.
				Cursor=Cursors.Default;
				return;
			}
			bool isFinalized=IsServed(isServedShown) ? FinalizeBatchRouted() : EtransL.FinalizeBatchPayment(_x835);
			if(!isFinalized) {
				Cursor=Cursors.Default;
				return;
			}
			string noteBefore=EtransCur.Note;
			EtransCur.Note=textNote.Text;//update happens in FormClosing
			Cursor=Cursors.Default;
			DialogResult=DialogResult.OK;
			CloseWithNote(noteBefore);
		}

		private void butDelete_Click(object sender,EventArgs e) {
			if(IsReadThroughApi) {
				if(!Reads_WaitForNow() || !EtransL.TryDeleteEra(_x835,_eraRead.DeleteRefusal==null,DeletedEras.GetOpenClaims(_x835))) {
					return;
				}
			}
			else if(!EtransL.TryDeleteEra(_x835,_x835.RefreshClaims().Select(x => new Hx835_ShortClaim(x)).ToList(),_listHx835_ShortClaimProcs,_listEtrans835Attaches)) {
				return;
			}
			_isEraDeleted=true;
			DialogResult=DialogResult.OK;
			Close();
		}

		private void butSave_Click(object sender,EventArgs e) {
			string noteBefore=EtransCur.Note;
			EtransCur.Note=textNote.Text;//update happens in FormClosing
			DialogResult=DialogResult.OK;
			if(PrefC.GetBool(PrefName.AgingCalculateOnBatchClaimReceipt)) {
				RunAgingForClaims();
			}
			CloseWithNote(noteBefore);
		}

		///<summary>Close, after EtransCur took the note. When the note is another and could not be saved, which was said, the window stays open with it: Save tries again, and the X closes it without the note.</summary>
		private void CloseWithNote(string noteBefore) {
			_isNoteToSave=_eraNoteBegun.IsChanged(EtransCur.Note);
			Close();
			if(_isNoteToSave && !IsDisposed && _formEtrans835Edit!=null) {//it stayed open
				EtransCur.Note=noteBefore;
				DialogResult=DialogResult.None;
			}
			_isNoteToSave=false;
		}

		private void FormEtrans835Edit_FormClosing(object sender,FormClosingEventArgs e) {
			if(_isEraDeleted || _x835==null) {//Its note, its summary and "ERA edit window closed" would be of an ERA that is gone, or that was never shown.
				_formEtrans835Edit=null;
				return;
			}
			//This originally only happened on OK click, but other buttons also close the form after claims are processed.
			bool isReceived=true;
			int indexColRecd=GetIndexColRecd();//B-ERA
			for(int i=0;i<gridClaimDetails.ListGridRows.Count;i++) {
				if(gridClaimDetails.ListGridRows[i].Cells[indexColRecd].Text=="") {//Will count as Recieved even if some claims are manually detached from the ERA ("Recd" column shows "N/A")
					isReceived=false;
					break;
				}
			}
			if(isReceived) {
				EtransCur.AckCode="Recd";
			}
			else {
				EtransCur.AckCode="";
			}
			if(CloseRouted(out bool isRefused)) {
				if(isRefused && _isNoteToSave) {
					e.Cancel=true;
					return;
				}
				_formEtrans835Edit=null;
				return;
			}
			Etranss.Update(EtransCur);
			Etrans835 etrans835=Etrans835s.GetByEtransNums(EtransCur.EtransNum).FirstOrDefault();
			if(etrans835==null) {
				etrans835=new Etrans835();
				etrans835.EtransNum=EtransCur.EtransNum;
			}
			Etrans835s.Upsert(etrans835,_x835);
			_formEtrans835Edit=null;
			SecurityLogs.MakeLogEntry(EnumPermType.InsPayCreate,0,"ERA edit window closed for "+RecordReferenceText.Of(RecordKind.Era,EtransCur.EtransNum)+", Carrier: "+_x835.PayerName+", Amount: "+EraShown.PaymentForLog(_x835)+", Date: "+EtransCur.DateTimeTrans+".");
		}
		
	}
}