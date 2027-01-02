using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using CodeBase;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;
using OpenPmsDentalBusiness.Api.InsuranceSetup;

namespace OpenPmsDental {
	public partial class EtransL {
		
		///<summary>Shows a print preview of the given x835.
		///Provide the a valid claimNum to preview a single claim from the x835.</summary>
		public static void PrintPreview835(X835 x835, long claimNum=0) {
			X835 x835Copy=EraL.GetForPaper(x835)?.Copy();
			if(x835Copy==null) {
				return;
			}
			Sheet sheet=SheetUtil.CreateSheet(SheetDefs.GetInternalOrCustom(SheetInternalType.ERA));
			if(claimNum!=0 && x835Copy.ListClaimsPaid.Any(x => x.ClaimNum==claimNum)) {
				x835Copy.ListClaimsPaid.RemoveAll(x => x.ClaimNum!=claimNum);
			}
			SheetParameter.GetParamByName(sheet.Parameters,"ERA").ParamValue=x835Copy;//Required param
			SheetParameter.GetParamByName(sheet.Parameters,"IsSingleClaimPaid").ParamValue=true;//Value is null if not set
			SheetFiller.FillFields(sheet);
			SheetPrinting.PrintEra(sheet,x835Copy,isPreviewMode:true);
		}

		///<summary>Either shows a single ERA if all claimNums share a single ERA.
		///Otherwise shows FormEtrans835PickEra to get user selection and show an ERA.</summary>
		public static void ViewEra(List<long> listClaimNums) {
			if(EraL.IsReadThroughApi) {
				List<Etrans> listEtranssOfClaims=EraL.GetErasOfClaims(listClaimNums,isMatchedOnly:true);
				if(listEtranssOfClaims!=null) {
					ViewEra(listEtranssOfClaims);
				}
				return;
			}
			List<Etrans835Attach> listEtrans835Attaches=Etrans835Attaches.GetForClaimNums(listClaimNums.ToArray());
			List<Etrans> listEtranss=Etranss.GetMany(listEtrans835Attaches.Select(x => x.EtransNum).ToArray());
			ViewEra(listEtranss);
		}
		
		///<summary>Print previews a specific claim on an ERA.</summary>
		public static void ViewEra(Claim claim) {
			if(EraL.IsReadThroughApi) {
				List<Etrans> listEtranssOfClaim=EraL.GetErasOfClaims(new List<long> { claim.ClaimNum },isMatchedOnly:false);
				if(listEtranssOfClaim!=null) {
					ViewEra(listEtranssOfClaim,claim.ClaimNum);
				}
				return;
			}
			List<Etrans835Attach> listAttaches=Etrans835Attaches.GetForClaimNums(claim.ClaimNum);
			List<Etrans> listEtranss=new List<Etrans>();
			if(listAttaches.Count==0) {
				listEtranss=Etranss.GetErasOneClaim(claim.ClaimIdentifier,claim.DateService);
			}
			else {
				listEtranss=Etranss.GetMany(listAttaches.Select(x => x.EtransNum).ToArray());
			}
			ViewEra(listEtranss,claim.ClaimNum);
		}
		
		///<summary></summary>
		private static void ViewEra(List<Etrans> listEtrans,long claimNumSpecific=0) {
			if(listEtrans.Count==0) {
				MsgBox.Show("X835","No matching ERAs could be located based on the claim identifier.");
				return;
			}
			if(listEtrans.Count==1) {//This also takes care of older 835s such that there are multiple 835s in 1 X12 msg but only 1 etrans row.
				ViewFormForEra(listEtrans[0],specificClaimNum:claimNumSpecific);
				return;
			}
			//Happens for new 835s when there are multiple 835s in the same X12 msg. There will be 1 etrans row for each 835 in the X12 msg.
			FormEtrans835PickEra formEtrans835PickEra=new FormEtrans835PickEra(listEtrans,claimNumSpecific);
			formEtrans835PickEra.Show();
		}

		///<summary>etrans must be the entire object due to butOK_Click(...) calling Etranss.Update(...).
		///Anywhere we pull etrans from Etranss.RefreshHistory(...) will need to pull full object using an additional query.
		///Eventually we should enhance Etranss.RefreshHistory(...) to return full objects.</summary>
		public static void ViewFormForEra(Etrans etrans,Form formParent=null,long specificClaimNum=0) {
			if(EraL.IsReadThroughApi) {//only its number counts: the window reads the rest, and asks which payment it is when there are several
				FormEtrans835Edit formEtrans835EditOfApi=new FormEtrans835Edit(specificClaimNum);
				formEtrans835EditOfApi.EtransCur=new Etrans { EtransNum=etrans.EtransNum };
				formEtrans835EditOfApi.TranSetId835="";
				formEtrans835EditOfApi.Show(formParent);
				return;
			}
			string messageText835=EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum);
			X12object x12Object835=new X12object(messageText835);
			List<string> listTranSetIds=x12Object835.GetTranSetIds();
			if(listTranSetIds.Count>=2 && etrans.TranSetId835=="") {//More than one EOB in the 835 and we do not know which one to pick.
				using FormEtrans835PickEob formEtrans835PickEob=new FormEtrans835PickEob(listTranSetIds,messageText835,etrans,doOpenEtrans835:true);
				formEtrans835PickEob.ShowDialog();
				return;
			}
			FormEtrans835Edit formEtrans835Edit=new FormEtrans835Edit(specificClaimNum);
			formEtrans835Edit.EtransCur=etrans;
			formEtrans835Edit.MessageText835=messageText835;
			formEtrans835Edit.TranSetId835=etrans.TranSetId835;//Empty or null string will cause the first EOB in the 835 to display.
			formEtrans835Edit.Show(formParent);//Non-modal but belongs to the parent form passed in so that it never shows behind.
		}

		///<summary>Returns an EraData which contains lists of Etrans, Etrans835s, and Etrans835Attaches limited by the passed in filters.
		///doShowPreAuths and doShowZeroPayments are the ERAs Automatically Processed report's filters (M2-ERA, Open Dental 25.4); true shows them.</summary>
		public static EraData GetEraDataFiltered(bool showStatusAndClinics,List<X835Status> listX835Statuses,List<long> listClinicNumsSelected,
			string amountMin,string amountMax,DateTime dateFrom,DateTime dateTo,string carrierName,string checkTraceNum,string controlId,bool includeAutomatableCarriersOnly,
			bool areAllClinicsSelected,List<X835AutoProcessed> listX835AutoProcessedsStatuses=null,bool includeAcknowledged=true,bool doShowPreAuths=true,
			bool doShowZeroPayments=true)
		{
			ODEvent.Fire(ODEventType.ProgressBar,Lan.g("FormEtrans835s","Refreshing history."));
			decimal insPaidMin=-1;
			if(amountMin!="") {
				insPaidMin=PIn.Decimal(amountMin);
			}
			decimal insPaidMax=-1;
			if(amountMax!="") {
				insPaidMax=PIn.Decimal(amountMax);
			}
			EraData eraData=new EraData();
			eraData.ListEtrans835s=Etrans835s.GetFiltered(dateFrom,dateTo,carrierName,checkTraceNum,insPaidMin,insPaidMax,controlId,
				listX835AutoProcessedsStatuses,includeAcknowledged,listX835Statuses.ToArray());
			eraData.ListEtrans=Etranss.GetMany(eraData.ListEtrans835s.Select(x => x.EtransNum).ToArray());
			eraData.ListAttached=Etrans835Attaches.GetForEtrans(false,eraData.ListEtrans.Select(x => x.EtransNum).ToArray());//Gets non-db columns also.
			bool isAll=areAllClinicsSelected || !showStatusAndClinics;//without the statuses there is no clinic box
			if(isAll) {
				listClinicNumsSelected=Clinics.GetClinicNumsOfAll(Security.CurUser);//empty: no limit
			}
			if(PrefC.HasClinicsEnabled && (!isAll || listClinicNumsSelected.Count>0)) {//Filter by selected clinics if applicable.
				ODEvent.Fire(ODEventType.ProgressBar,Lan.g("FormEtrans835s","Filtering by clinic."));
				List<long> listEtransNumsMatched=eraData.ListAttached.Select(x => x.EtransNum).Distinct().ToList();
				eraData.ListAttached=eraData.ListAttached.FindAll(x => Clinics.IsInClinics(x.ClinicNum,listClinicNumsSelected));
				List<long> listEtransNums=eraData.ListAttached.Select(x => x.EtransNum).Distinct().ToList();
				//With "All", one without a matched claim is of no clinic: everybody sees it.
				eraData.ListEtrans=eraData.ListEtrans.FindAll(x => listEtransNums.Contains(x.EtransNum) || (isAll && !listEtransNumsMatched.Contains(x.EtransNum)));
			}
			//Ensure listFilteredEtrans835s are listed in same order and with same total count as the listEtransFiltered.
			eraData.ListEtrans835s=eraData.ListEtrans.Select(x => eraData.ListEtrans835s.FirstOrDefault(y => y.EtransNum==x.EtransNum)).ToList();
			if(!doShowPreAuths || !doShowZeroPayments) {//M2-ERA (25.4): Show PreAuths and Show $0 Payments of the ERAs Automatically Processed report.
				ODEvent.Fire(ODEventType.ProgressBar,Lan.g("FormEtrans835s","Filtering PreAuths and $0 payments."));
				Etrans835s.RemoveHiddenForAutoProcessedReport(eraData.ListEtrans,eraData.ListEtrans835s,doShowPreAuths,doShowZeroPayments);
			}
			if(includeAutomatableCarriersOnly) {
				ODEvent.Fire(ODEventType.ProgressBar,Lan.g("FormEtrans835s","Filtering by automatable carriers."));
				FilterAutomatableERAs(eraData.ListEtrans,eraData.ListEtrans835s,eraData.ListAttached);
			}
			eraData.HashSetInsPaidNotRead=Etrans835s.GetEtransNumsAmountNotRead(eraData.ListEtrans,eraData.ListEtrans835s);
			return eraData;
		}

		///<summary>Removes Etrans and their associated Etrans835s from the lists passed in if they are not for automatable carriers.</summary>
		private static void FilterAutomatableERAs(List<Etrans> listEtranss,List<Etrans835> listEtrans835sFiltered,List<Etrans835Attach> listEtrans835Attaches) {
			List<Carrier> listCarriersForAllEtrans=Carriers.GetCarriers(listEtrans835Attaches.Select(x => x.CarrierNum).Distinct().ToList());
			for(int i=listEtranss.Count-1;i>=0;i--) {
				List<long> listCarrierNumsForEtrans=listEtrans835Attaches.FindAll(x => x.EtransNum==listEtranss[i].EtransNum).Select(x => x.CarrierNum).ToList();
				List<Carrier> listCarriersForEtrans=listCarriersForAllEtrans.FindAll(x => listCarrierNumsForEtrans.Contains(x.CarrierNum));
				Etrans835 etrans835=listEtrans835sFiltered.FirstOrDefault(x => x.EtransNum==listEtranss[i].EtransNum);
				bool isEtransAutomatable=Etranss.IsEtransAutomatable(listCarriersForEtrans,etrans835.PayerName,isFullyAutomatic:false);
				if(isEtransAutomatable) {
					continue;//Keep the etrans and its status in the lists.
				}
				//Otherwise, remove the etrans and its etrans835 from the lists if it cannot be automated.
				listEtranss.RemoveAt(i);
				listEtrans835sFiltered.RemoveAt(i);
			}
		}

		///<summary>Inserts Etrans835s for etrans that don't have them between(inclusive) the dateFrom and dateTo passed in.</summary>
		public static void AddMissingEtrans835s(DateTime dateFrom,DateTime dateTo) {
			if(ClaimsEraRouted.AddMissingSummaries(dateFrom,dateTo)) {//CLAIMS-MOVE-6: the API makes them (addMissingEraSummaries).
				return;
			}
			List<long> listEtransNumsMissingEtrans835s=Etranss.GetErasMissingEtrans835(dateFrom,dateTo);
			List<Etrans> listEtransMissingEtrans835s=Etranss.GetMany(listEtransNumsMissingEtrans835s.ToArray());
			//Running a set of queries/commands here for each ERA is fine because this will only happen once for each ERA and we have a progress bar.
			for(int i=0;i<listEtransMissingEtrans835s.Count;i++) {
				ODEvent.Fire(ODEventType.ProgressBar,Lan.g("FormEtrans835s","Creating Etrans835 records")+" "+(i+1)+"/"+listEtransMissingEtrans835s.Count);
				string messageText835=EtransMessageTexts.GetMessageText(listEtransMissingEtrans835s[i].EtransMessageTextNum);
				List<Etrans835Attach> listEtrans835Attaches=Etrans835Attaches.GetForEtrans(listEtransMissingEtrans835s[i].EtransNum);
				X835 x835=new X835(listEtransMissingEtrans835s[i],messageText835,listEtransMissingEtrans835s[i].TranSetId835,listEtrans835Attaches);
				Etrans835 etrans835=new Etrans835();
				etrans835.EtransNum=listEtransMissingEtrans835s[i].EtransNum;
				Etrans835s.Upsert(etrans835,x835);
			}
		}

		///<summary>Try to navigate to the account of the patient on an Hx835_Claim.</summary>
		public static void GoToAccountForHx835_Claim(Hx835_Claim hx835_ClaimPaid) {
			if(hx835_ClaimPaid.ClaimNum!=0) {
				Claim claim=hx835_ClaimPaid.StateOfApi?.Claim??Claims.GetClaim(hx835_ClaimPaid.ClaimNum);
				if(claim!=null) {
					GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:claim.PatNum);
					return;
				}
			}
			PtTableSearchParams ptTableSearchParams=new PtTableSearchParams(false,hx835_ClaimPaid.PatientName.Lname,hx835_ClaimPaid.PatientName.Fname,"","",false,
				"","","","","",0,false,false,DateTime.MinValue,0,"","","","","","");
			ptTableSearchParams.RowsMax=2;//only whether it is one patient
			DataTable tablePt=Patients.GetPtDataTable(ptTableSearchParams);//Mimics FormPatientSelect.cs
			if(tablePt.Rows.Count==0) {
				MsgBox.Show("X835","Patient could not be found.  Please manually attach to a claim and try again.");
				return;
			}
			if(tablePt.Rows.Count==1) {
				GlobalFormOpenDental.GoToModule(EnumModuleType.Account,patNum:PIn.Long(tablePt.Rows[0]["PatNum"].ToString()));
				return;
			}
			MsgBox.Show("X835","Multiple patients with same name found.  Please manually attach to a claim and try again.");
		}
		
		///<summary>Attempts to delete all etrans data for the given x835, returns true if successful otherwise false.
		///Prompts user in either case.</summary>
		public static bool TryDeleteEra(X835 x835,List<Hx835_ShortClaim> listHx835_ShortClaims,List<Hx835_ShortClaimProc> listHx835_ShortClaimProcs, List<Etrans835Attach> listEtrans835Attaches) {
			X835Status x835Status=x835.GetStatusForDelete(x835.GetClaimDataList(listHx835_ShortClaims),listHx835_ShortClaimProcs,listEtrans835Attaches);
			return TryDeleteEra(x835,x835Status.In(X835Status.FinalizedAllDetached,X835Status.Unprocessed));
		}

		///<summary>canDelete: none of its claims is received, as far as anybody can tell. listOpenClaims: those that are still open, each as staff know it; asks once more then (ERA-AGAIN).</summary>
		public static bool TryDeleteEra(X835 x835,bool canDelete,List<string> listOpenClaims=null) {
			if(!canDelete) {
				MsgBox.Show("X835","You cannot delete an ERA with received claims attached.  Manually change status of attached claims before trying again.");
				return false;
			}
			if(!MsgBox.Show("X835",MsgBoxButtons.YesNo,"You are about to delete this ERA.\r\nContinue?")) {
				return false;
			}
			if(!listOpenClaims.IsNullOrEmpty()) {
				if(MessageBox.Show(DeletedEras.GetQuestionOpenClaims(listOpenClaims),"",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) {
					return false;
				}
			}
			try {
				if(OpenPmsDentalBusiness.Api.ApiClaims.IsClaimsAreaServed()) {//CLAIMS-MOVE-6: through deleteEra, which checks the same again.
					OpenPmsDentalBusiness.Api.ApiClaims.DeleteEra(x835.EtransSource.EtransNum);
					return true;
				}
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("CLAIMS-MOVE: deleteEra for etrans "+x835.EtransSource.EtransNum+" refused: "+ex.ToLogLine());
				MessageBox.Show(ClaimsAreaRouted.GetUserText(ex));
				return false;
			}
			Etranss.Delete835(x835.EtransSource);
			return true;
		}

		///<summary>This function creates the payment claimprocs and displays the payment entry window.
		///Warns the user if a supplemental payment is going to be made. Prompts user to choose an insurance payment plan to associate the payment to
		///if multiple plans are available.</summary>
		public static void ImportEraClaimData(X835 x835,Hx835_Claim hx835_ClaimPaid,Claim claim,Patient patient,List<ClaimProc> listClaimProcsForClaim) {
			bool isClaimsAreaServed;
			EraClaimPayRouted eraClaimPayRouted;
			string errorTextPreview;
			try {
				//CLAIMS-MOVE-6 follow-up (G18 of docs/specs/claims-move-program.md): with the claims area served, previewEraClaim asks the program's
				//questions and answers the window's rows without writing; the window saves through receiveEraClaim and splits through splitEraClaim.
				bool isThisEraSaid=false;//then the rows that name an ERA can name this one: what stands on the claim was said, and nothing of another ERA
				isClaimsAreaServed=ClaimsPaymentRouted.PreviewEraClaimIfServed(x835.EtransSource.EtransNum,hx835_ClaimPaid.ClpSegmentIndex,claim,
					listClaimProcsForClaim,x => {
						OpenPmsDentalBusiness.Api.ApiQuestion apiQuestion=isThisEraSaid ? x : AddSums(x,hx835_ClaimPaid,claim);
						isThisEraSaid|=x.Code==ClaimsPaymentRouted.CodeEraClaimAlreadyEntered;
						return ClaimsApiQuestionL.Ask(apiQuestion);
					},out eraClaimPayRouted,out errorTextPreview);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//The API owns the claims area and does not answer: nothing is written.
				MessageBox.Show(ex.Message);
				return;
			}
			if(isClaimsAreaServed) {
				ImportEraClaimDataRouted(x835,hx835_ClaimPaid,claim,patient,eraClaimPayRouted,errorTextPreview);
				return;
			}
			if(!ConfirmEraClaimNotEnteredYet(x835,hx835_ClaimPaid,listClaimProcsForClaim)) {//M2-ERA (26.1)
				return;
			}
			List<Etrans835Attach> listEtrans835Attaches=Etrans835Attaches.GetForEtransNumOrClaimNums(false,x835.EtransSource.EtransNum,claim.ClaimNum);
			bool hasThisEra=EraClaimProcLinks.GetEnteredFromEraClaim(hx835_ClaimPaid,listClaimProcsForClaim,listEtrans835Attaches).Count>0;
			bool isSupplementalPay=(claim.ClaimStatus=="R" || listClaimProcsForClaim.All(x => x.Status.In(
			ClaimProcStatus.Received,ClaimProcStatus.Supplemental)));
			//Warn user if they selected a claim which is already received, so they do not accidentally enter a supplemental payment when they meant to enter a new payment.
			if(isSupplementalPay) {
				string textSums=hasThisEra ? "" : EraTypedBefore.GetTextOfSums(hx835_ClaimPaid,listClaimProcsForClaim);
				string question=Lan.g("FormEtrans835Edit","You are about to post supplemental payments to this claim.\r\nContinue?");
				if(MessageBox.Show((textSums=="" ? "" : textSums+"\r\n")+question,"",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)!=DialogResult.Yes) {
					return;
				}
			}
			long insPayPlanNum=0;
			if(claim.ClaimType!="PreAuth" && claim.ClaimType!="Cap") {//By definition, capitation insurance pays in one lump-sum, not over an extended period of time.
				//By sending in ClaimNum, we ensure that we only get the payplan a claimproc from this claim was already attached to or payplans with no claimprocs attached.
				List<PayPlan> listPayPlans=PayPlans.GetValidInsPayPlans(claim.PatNum,claim.PlanNum,claim.InsSubNum,claim.ClaimNum);
				if(listPayPlans.Count==1) {
					insPayPlanNum=listPayPlans[0].PayPlanNum;
				}
				if(listPayPlans.Count>1) {
					//More than one valid PayPlan.
					using FormPayPlanSelect formPayPlanSelect=new FormPayPlanSelect(listPayPlans);
					formPayPlanSelect.ShowDialog();//Modal because this form allows editing of information.
					if(formPayPlanSelect.DialogResult==DialogResult.OK) {
						insPayPlanNum=formPayPlanSelect.PayPlanNumSelected;
					}
				}
			}
			List<ClaimProc> listClaimProcsForClaimModified=listClaimProcsForClaim.Select(x => x.Copy()).ToList();
			List<EraLineWithoutRow> listEraLinesWithoutRow=new List<EraLineWithoutRow>();
			EraRowsNotRead eraRowsNotRead=new EraRowsNotRead();
			Etranss.TryImportEraClaimData(x835,hx835_ClaimPaid,claim,patient,isAutomatic:false,listClaimProcsForClaimModified,insPayPlanNum,listEraLinesWithoutRow:listEraLinesWithoutRow,
				eraRowsNotRead:eraRowsNotRead);
			Family family=Patients.GetFamily(claim.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<PatPlan> listPatPlans=PatPlans.Refresh(claim.PatNum);
			using FormEtrans835ClaimPay formEtrans835ClaimPay=new FormEtrans835ClaimPay(x835,hx835_ClaimPaid,claim,patient,family,listInsPlans,listPatPlans,listInsSubs,isSupplementalPay);
			formEtrans835ClaimPay.ListClaimProcs=listClaimProcsForClaimModified;
			formEtrans835ClaimPay.ListEraLinesWithoutRow=listEraLinesWithoutRow;
			formEtrans835ClaimPay.EraRowsNotRead=eraRowsNotRead;
			if(formEtrans835ClaimPay.ShowDialog()!=DialogResult.OK) {//Modal because this window can edit information
				//Supplemental Claimprocs are pre-inserted in TryImportEraClaimData, so we must delete any new claim procs if cancel was clicked.
				List<long> listClaimProcNumsForClaim=listClaimProcsForClaim.Select(x => x.ClaimProcNum).ToList();
				//Any claimprocs in the modified list that were not in the original list, were inserted by TryImportEraClaimData() above.
				List<ClaimProc> listClaimProcsToDelete=listClaimProcsForClaimModified.FindAll(x => !listClaimProcNumsForClaim.Contains(x.ClaimProcNum));
				ClaimProcs.DeleteMany(listClaimProcsToDelete);
			}
		}

		///<summary>The API's question about a supplemental payment, or about one of this ERA that was entered already, with the sums before it when the claim has a payment already (EraTypedBefore). Another question stays as it is, and so does one whose sums can't be read, or to which
		///the API has another answer than Yes and No: then it says the sums itself.</summary>
		private static OpenPmsDentalBusiness.Api.ApiQuestion AddSums(OpenPmsDentalBusiness.Api.ApiQuestion apiQuestion,Hx835_Claim hx835_ClaimPaid,Claim claim) {
			bool isEnteredAlready=apiQuestion.Code==ClaimsPaymentRouted.CodeEraClaimAlreadyEntered;
			if((!isEnteredAlready && apiQuestion.Code!=ClaimsPaymentRouted.CodeEraSupplemental) || apiQuestion.Choices.Count>2 || apiQuestion.HasPayment) {
				return apiQuestion;
			}
			string textSums;
			try {
				List<ClaimProc> listClaimProcs=ClaimProcs.RefreshForClaims(new List<long> { claim.ClaimNum });
				textSums=isEnteredAlready ? EraTypedBefore.GetTextStands(listClaimProcs) : EraTypedBefore.GetTextOfSums(hx835_ClaimPaid,listClaimProcs);
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {
				OpenPmsDentalBusiness.Api.ApiLog.Write("ERA: a question before an ERA's payment is asked without the sums: "+ex.ToLogLine());
				return apiQuestion;
			}
			return textSums=="" ? apiQuestion : new OpenPmsDentalBusiness.Api.ApiQuestion(apiQuestion.Code,textSums+"\r\n"+apiQuestion.Text,apiQuestion.Choices,apiQuestion.ClaimNums);
		}

		///<summary>CLAIMS-MOVE-6 follow-up (G18): ImportEraClaimData with the claims area served: the program's questions (entered already, the same
		///payment from another ERA, a supplemental payment, the insurance payment plan) are previewEraClaim's, asked before the window; the window
		///opens on the preview's rows and writes through receiveEraClaim and splitEraClaim.</summary>
		private static void ImportEraClaimDataRouted(X835 x835,Hx835_Claim hx835_ClaimPaid,Claim claim,Patient patient,EraClaimPayRouted eraClaimPayRouted,
			string errorText)
		{
			if(eraClaimPayRouted==null) {//A question answered No or cancelled (nothing shown), or refused
				if(errorText!="") {
					MessageBox.Show(errorText);
				}
				return;
			}
			bool isRead=eraClaimPayRouted.Facts!=null;//READS-DEPOSITS: the window reads the rest when a row is opened
			Family family=isRead ? null : Patients.GetFamily(claim.PatNum);
			List<InsSub> listInsSubs=isRead ? new List<InsSub>() : InsSubs.RefreshForFam(family);
			List<InsPlan> listInsPlans=isRead ? new List<InsPlan>() : InsPlans.RefreshForSubList(listInsSubs);
			List<PatPlan> listPatPlans=isRead ? new List<PatPlan>() : PatPlans.Refresh(claim.PatNum);
			using FormEtrans835ClaimPay formEtrans835ClaimPay=new FormEtrans835ClaimPay(x835,hx835_ClaimPaid,claim,patient,family,listInsPlans,listPatPlans,
				listInsSubs,eraClaimPayRouted.IsSupplemental);
			formEtrans835ClaimPay.ListClaimProcs=eraClaimPayRouted.ListClaimProcs;
			formEtrans835ClaimPay.EraClaimPayRouted=eraClaimPayRouted;
			formEtrans835ClaimPay.ListEraLinesWithoutRow=eraClaimPayRouted.GetLinesWithoutRow(hx835_ClaimPaid);
			formEtrans835ClaimPay.EraRowsNotRead=eraClaimPayRouted.EraRowsNotRead;
			formEtrans835ClaimPay.ShowDialog();//Modal; nothing was inserted before it, so a Cancel deletes nothing.
		}

		///<summary>M2-ERA (Open Dental 26.1): claimprocs remember the ERA claim they were entered from (claimproc.Etrans835AttachNum). Before payment
		///from an ERA claim is entered, warns when it was already entered from this ERA claim, or from another ERA that carries the same payment (same
		///check or EFT trace number and payer). Returns false when the user chooses not to continue. Reads the database, so a window that was open a
		///while still sees what another workstation entered.</summary>
		private static bool ConfirmEraClaimNotEnteredYet(X835 x835,Hx835_Claim hx835_ClaimPaid,List<ClaimProc> listClaimProcsForClaim) {
			if(x835?.EtransSource==null || hx835_ClaimPaid==null || hx835_ClaimPaid.ClaimNum==0 || listClaimProcsForClaim==null) {
				return true;
			}
			List<Etrans835Attach> listEtrans835Attaches=Etrans835Attaches.GetForEtransNumOrClaimNums(false,x835.EtransSource.EtransNum,hx835_ClaimPaid.ClaimNum);
			if(EraClaimProcLinks.GetEnteredFromEraClaim(hx835_ClaimPaid,listClaimProcsForClaim,listEtrans835Attaches).Count>0) {
				string textStands=EraTypedBefore.GetTextStands(listClaimProcsForClaim);
				return MessageBox.Show((textStands=="" ? "" : textStands+"\r\n")+Lan.g("FormEtrans835Edit","Payment from this ERA claim was already entered on this claim. "
					+"Entering it again would post the payment twice.\r\nContinue?"),"",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
			}
			List<Hx835_ShortClaimProc> listHx835_ShortClaimProcs=listClaimProcsForClaim.Select(x => new Hx835_ShortClaimProc(x)).ToList();
			if(EraClaimProcLinks.GetEtransNumsWithSamePayment(hx835_ClaimPaid,listHx835_ShortClaimProcs,listEtrans835Attaches).Count>0) {
				return MsgBox.ShowDefaultNo("FormEtrans835Edit",MsgBoxButtons.YesNo,"This claim was already paid from another ERA with the same check or EFT trace "
					+"number. This ERA may have been received twice.\r\nContinue?");
			}
			return true;
		}

		///<summary>question: EraTypedBefore.GetQuestionFinalize; "" asks nothing.</summary>
		public static bool MayFinalize(string question) {
			return question=="" || MessageBox.Show(question,"",MessageBoxButtons.YesNo,MessageBoxIcon.None,MessageBoxDefaultButton.Button2)==DialogResult.Yes;
		}

		///<summary>Returns false if an error is encountered and payment is not finalized.
		///Attempts to finalize the batch insurance payment for an ERA. The user will finish this process in FormClaimPayBatch.
		///Warns the user if there are preauths that need to be detached, there are unreceived claims,
		///there are claimprocs that are not recieved, or all claims are detached and no payment can be created.</summary>
		public static bool FinalizeBatchPayment(X835 x835) {
			List<Hx835_Claim> listHx835_ClaimsSkippedPreauths=x835.ListClaimsPaid.FindAll(x => x.IsPreauth && !x.IsAttachedToClaim);
			if(listHx835_ClaimsSkippedPreauths.Count>0
				&& !MsgBox.Show("X835",MsgBoxButtons.YesNo,
				"There are preauths that have not been attached to an internal claim or have not been detached from the ERA.  "
				+"Would you like to automatically detach and ignore these preauths?")) {
				return false;
			}
			List<Claim> listClaims;
			try {
				listClaims=x835.GetClaimsForFinalization();
			}
			catch(OpenPmsDentalBusiness.Api.ApiException ex) {//CLAIMS-MOVE-13 (gap b): the preauths' detach through the API failed; nothing finalized
				OpenPmsDentalBusiness.Api.ApiLog.Write("CLAIMS-MOVE-13: the ERA's skipped preauths could not be detached (ERA "
					+x835.EtransSource.EtransNum.ToString(System.Globalization.CultureInfo.InvariantCulture)+"): "+ex.ToLogLine());
				MessageBox.Show(ClaimsAreaRouted.GetUserText(ex));
				return false;
			}
			if(listClaims.Count==0) {
				MsgBox.Show("X835","All claims have been detached from this ERA or are preauths (there is no payment).  Click OK to close the ERA instead.");
				return false;
			}
			if(listClaims.Exists(x => x.ClaimNum==0 || x.ClaimStatus!="R")) {
				#region Column width: PatNum
				int patNumColumnLength=6;//Minimum of 6 because that is the width of the column name "PatNum"
				if(listClaims.Exists(x => x.ClaimNum!=0)) {//There are claims that were found in DB, need to consider claim.PatNum.ToString() lengths.
					patNumColumnLength=Math.Min(8,Math.Max(patNumColumnLength,listClaims.Max(x => x.PatNum.ToString().Length)));
				}
				#endregion
				#region Column width: Patient
				List<long> listPatNums=listClaims.Select(x=>x.PatNum).Distinct().ToList();
				List<Patient> listPatientsLims=Patients.GetLimForPats(listPatNums);
				int maxLen=0;
				//To determine what the longest patient name is, loop through the list and set maxLen to the longest name.
				for(int i=0;i<listPatientsLims.Count;i++){
					string strName=Patients.GetNameLF(listPatientsLims[i]);
					if(strName.Length>maxLen){
						maxLen=strName.Length;
					}
				}
				int maxNamesLength=Math.Max(7,maxLen);//Minimum of 7 to account for column title width "Patient".
				int maxX835NameLength=0;
				if(listClaims.Exists(x => x.ClaimNum==0)) {//There is a claim that could not be found in the DB. Must consider Hx835_Claims.PatientName lengths.
					maxX835NameLength=listClaims
					.Where(x => x.ClaimNum==0)
					.Max(x => ((Hx835_Claim)x.TagOD).PatientName.GetShown().Length);
				}
				int maxColumnLength=Math.Max(maxNamesLength,maxX835NameLength);
				#endregion
				#region Construct msg
				string msg="One or more claims are not received.\r\n"
				+"You must receive all of the following claims before finializing payment:\r\n";
				msg+="-------------------------------------------------------------------\r\n";
				msg+="PatNum".PadRight(patNumColumnLength)+"\t"+"Patient".PadRight(maxColumnLength)+"\tDOS       \tTotal Fee\r\n";
				msg+="-------------------------------------------------------------------\r\n";
				for(int i = 0;i<listClaims.Count;i++) {
					if(listClaims[i].ClaimNum==0) {//Current claim was not found in DB and was not detached, so we will use the Hx835_Claim object to get name.
						Hx835_Claim hx835_Claim=(Hx835_Claim)listClaims[i].TagOD;
						msg+="".PadRight(patNumColumnLength)+"\t"//Blank PatNum because unknown.
							+hx835_Claim.PatientName.GetShown().PadRight(maxColumnLength)+"\t"
							+(hx835_Claim.IsDateServiceNotRead ? "" : EraShown.Date(hx835_Claim.DateServiceStart)).PadRight(10)+"\t"
							+(EraShown.IsKnown(hx835_Claim,EnumEraAmount.Fee) ? POut.Decimal(hx835_Claim.ClaimFee) : "")+"\r\n";
						continue;
					}
					//Current claim was found in DB, so we will use Claim object
					Claim claim=listClaims[i];
					if(claim.ClaimStatus=="R") {
						continue;
					}
					string name=listPatientsLims.Find(x=>x.PatNum==claim.PatNum).GetNameLF().PadRight(maxColumnLength);//why the padRight?
					msg+=claim.PatNum.ToString().PadRight(patNumColumnLength).Substring(0,patNumColumnLength)+"\t"//and especially why the useless substring? 
						+name.Substring(0,maxColumnLength)+"\t"
						+claim.DateService.ToShortDateString()+"\t"
						+POut.Double(claim.ClaimFee)+"\r\n";
				}
				#endregion
				using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(msg);
				msgBoxCopyPaste.ShowDialog();
				return false;
			}
			List<ClaimProc> listClaimProcsAll=ClaimProcs.RefreshForClaims(listClaims.Where(x => x.ClaimNum!=0).Select(x=>x.ClaimNum).ToList());
			if(listClaimProcsAll.Exists(x => !x.Status.In(ClaimProcStatus.Received,ClaimProcStatus.Supplemental,ClaimProcStatus.CapClaim))) {
				int patNumColumnLength=Math.Max(6,listClaimProcsAll.Max(x => x.PatNum.ToString().Length));//PatNum column length
				List<long> listPatNums=listClaims.Select(x=>x.PatNum).Distinct().ToList();
				List<Patient> listPatientsLims=Patients.GetLimForPats(listPatNums);
				int maxNamesLength=0;
				//To determine what the longest patient name is, loop through the list and set maxLen to the longest name.
				for(int i=0;i<listPatientsLims.Count;i++){
					string strName=Patients.GetNameLF(listPatientsLims[i]);
					if(strName.Length>maxNamesLength){
						maxNamesLength=strName.Length;
					}
				}
				#region Construct msg
				string msg="One or more claim procedures are set to the wrong status and are not ready to be finalized.\r\n"
				+"The acceptable claim procedure statuses are Received, Supplemental and CapClaim.\r\n"
				+"The following claims have claim procedures which need to be modified before finalizing:\r\n";
				msg+="-------------------------------------------------------------------\r\n";
				msg+="PatNum".PadRight(patNumColumnLength)+"\t"+"Patient".PadRight(maxNamesLength)+"\tDOS       \tTotal Fee\r\n";
				msg+="-------------------------------------------------------------------\r\n";
				for(int i=0;i<listClaims.Count;i++){
					List<ClaimProc> listClaimProcs=listClaimProcsAll.FindAll(x=>x.ClaimNum==listClaims[i].ClaimNum);
					if(listClaimProcs.All(x => x.Status.In(ClaimProcStatus.Received,ClaimProcStatus.Supplemental,ClaimProcStatus.CapClaim))) {
						continue;
					}
					string name=listPatientsLims.Find(x=>x.PatNum==listClaims[i].PatNum).GetNameLF().PadRight(maxNamesLength);
					msg+=listClaims[i].PatNum.ToString().PadRight(patNumColumnLength).Substring(0,patNumColumnLength)+"\t"
						+name.Substring(0,maxNamesLength)+"\t"
						+listClaims[i].DateService.ToShortDateString()+"\t"
						+POut.Double(listClaims[i].ClaimFee)+"\r\n";
				}
				#endregion
				using MsgBoxCopyPaste msgBoxCopyPaste=new MsgBoxCopyPaste(msg);
				msgBoxCopyPaste.ShowDialog();
				return false;
			}
			if(Etranss.IsFinalizedAlready(listClaimProcsAll)) {
				MsgBox.Show("X835",Etranss.TextFinalizedAlready);
				return false;
			}
			x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listEtrans835Attaches,out List<Hx835_ShortClaimProc> listHx835_ShortClaimProcs);
			if(!MayFinalize(EraTypedBefore.GetQuestionFinalize(x835,listClaimProcsAll,x => x.IsProcessed(listHx835_ShortClaimProcs,listEtrans835Attaches),listEtrans835Attaches,
				isFinalized:EraTypedBefore.IsFinalized(x835.GetStatus()))))
			{
				return false;
			}
			ClaimPayment claimPayment=new ClaimPayment();
			Patient patient=Patients.GetPat(listClaims[0].PatNum);
			if(!Etranss.TryFinalizeBatchPayment(x835,listClaims,listClaimProcsAll,patient.ClinicNum,claimPayment)) {
				return false;
			}
			Family family=Patients.GetFamily(patient.PatNum);
			FormClaimEdit.FormFinalizePaymentHelper(claimPayment,listClaims[0],patient,Patients.GetFamily(patient.PatNum));
			return true;
		}

		#region Import Insurance Plans

		///<summary>For the given x834, imports all of the information about insurance plans.</summary>
		///<param name="x834">The x834 object. This was generated by taking the .834 and parsing the text.</param>
		///<param name="listPatientsFor834ImportsLimited">A list of all patients from the database.</param>
		///<param name="doCreatePatient">Indicates if a new patient should be made automatically when no patients are found. Correlates to 
		///PrefName.Ins834IsPatientCreate.</param>
		///<param name="doDropExistingInsurance">Indicates that all patient plans that are not in the 834 will be dropped. Correlated to 
		///PrefName.Ins834DropExistingPatPlans</param>
		///<param name="stringBuilderErrorMessages">A stringbuilder that contains any errors.</param>
		///<param name="actionShowStatus">An optional action to take that shows the status of the process to the user via the UI. The current row/index of
		///the patient is the first parameter to the action. The second is the current patient.</param>
		public static ImportInsurancePlansReturnData ImportInsurancePlansUsingPatientLimited(X834 x834,List<PatientFor834Import> listPatientsFor834ImportsLimited,bool doCreatePatient,bool doCreateEmployer,bool doDropExistingInsurance, Action<int,Patient> actionShowStatus = null){
			if(OpenPmsDentalBusiness.Api.PatientsArea.MemberMatches.IsOn()) {//PLAIN-READS
				OpenPmsDentalBusiness.Api.PatientsArea.MemberMatches.AddNewOnes(x834.ListTransactions.SelectMany(x => x.ListMembers).Select(x => x.Pat).ToList(),listPatientsFor834ImportsLimited);
			}
			//MA-ROUTE-INS: patients and insurance setup are switched on together; with only one of them the import writes both itself.
			bool isRouted=InsuranceCalls.IsOn() && !OpenPmsDentalBusiness.Api.PatientsArea.PatientCalls.IsDirect();
			using IDisposable keptDirectPatients=isRouted ? null : OpenPmsDentalBusiness.Api.PatientsArea.PatientCalls.KeepDirect();
			using IDisposable keptDirectInsurance=isRouted ? null : InsuranceCalls.KeepDirect();
			ImportInsurancePlansReturnData importInsurancePlansReturnData=new ImportInsurancePlansReturnData();
			int rowIndex=1;
			importInsurancePlansReturnData.stringBuilderErrorMessages=new StringBuilder();
			List<int> listImportedSegments=new List<int> ();//Used to reconstruct the 834 with imported patients removed.
			for(int i = 0;i<x834.ListTransactions.Count;i++) {
				Hx834_Tran hx834_Tran=x834.ListTransactions[i];
				if(string.IsNullOrWhiteSpace(hx834_Tran.Payer?.Name)) {
					//api-insurance-setup.md, bug 57: the carrier would have no name, and the next such payer would get its plans. The members stay in the file.
					importInsurancePlansReturnData.skippedPatsCount+=hx834_Tran.ListMembers.Count;
					importInsurancePlansReturnData.AddPayerRefused(hx834_Tran.Payer?.IdentificationCode,hx834_Tran.ListMembers.Count);
					rowIndex+=hx834_Tran.ListMembers.Sum(x => Math.Max(1,x.ListHealthCoverage.Count));
					continue;
				}
				for(int j = 0;j<hx834_Tran.ListMembers.Count;j++) {
					Hx834_Member hx834_Member=hx834_Tran.ListMembers[j];
					actionShowStatus?.Invoke(rowIndex,hx834_Member.Pat);
					//The patient's status is not affected by the maintenance code.  After reviewing all of the possible maintenance codes in 
					//member.MemberLevelDetail.MaintenanceTypeCode, we believe that all statuses suggest either insert or update, except for "Cancel".
					//Nathan and Derek feel that archiving the patinet in response to a Cancel request is a bit drastic.
					//Thus we ignore the patient maintenance code and always assume insert/update.
					//Even if the status was "Cancel", then updating the patient does not hurt.
					bool isMemberImported=false;
					bool isMultiMatch=false;
					if(importInsurancePlansReturnData.isStopped) {
						importInsurancePlansReturnData.skippedPatsCount++;
						continue;
					}
					if(isRouted) {
						isMemberImported=ImportMemberRouted(hx834_Tran,hx834_Member,listPatientsFor834ImportsLimited,doCreatePatient,doCreateEmployer,doDropExistingInsurance,
							importInsurancePlansReturnData);
						rowIndex+=Math.Max(0,hx834_Member.ListHealthCoverage.Count-1);
						if(isMemberImported) {
							listImportedSegments.AddRange(GetSegments834(x834,hx834_Tran,j));
						}
						rowIndex++;
						continue;
					}
					if(hx834_Member.Pat.PatNum==0) {
						//The patient may need to be created below.  However, the patient may have already been inserted in a pervious iteration of this loop
						//in following scenario: Two different 834s include updates for the same patient and both documents are being imported at the same time.
						//If the patient was already inserted, then they would show up in _listPatients and also in the database.  Attempt to locate the patient
						//in _listPatients again before inserting.
						List <PatientFor834Import> listPatientFor834ImportsMatches=PatientFor834Import.GetPatientLimitedsByNameAndBirthday(hx834_Member.Pat,listPatientsFor834ImportsLimited);
						PatientFor834Import.FilterMatchingList(ref listPatientFor834ImportsMatches);
						if(listPatientFor834ImportsMatches.Count==1) {
							hx834_Member.Pat.PatNum=listPatientFor834ImportsMatches[0].PatNum;
						}
						else if(listPatientFor834ImportsMatches.Count > 1) {
							isMultiMatch=true;
						}
					}
					if(isMultiMatch) {
						importInsurancePlansReturnData.skippedPatsCount++;
					}
					else if(hx834_Member.Pat.PatNum==0 && doCreatePatient) {
						//The code here mimcs the behavior of FormPatientSelect.butAddPt_Click().
						hx834_Member.IsEmailLeftOut=PatientEmailRule.KeepEmailIfTaken(hx834_Member.Pat,"");//UNIQUE-EMAIL, as MergePatientIntoDbPatient
						Patients.Insert(hx834_Member.Pat,false);
						Patient patientOldMember=hx834_Member.Pat.Copy();
						hx834_Member.Pat.PatStatus=PatientStatus.Patient;
						hx834_Member.Pat.BillingType=PIn.Long(ClinicPrefs.GetPrefValue(PrefName.PracticeDefaultBillType,Clinics.ClinicNum));
						if(!PrefC.GetBool(PrefName.PriProvDefaultToSelectProv)) {
							//Set the patients primary provider to the practice default provider.
							hx834_Member.Pat.PriProv=Providers.GetDefaultProvider().ProvNum;
						}
						hx834_Member.Pat.ClinicNum=Clinics.ClinicNum;
						hx834_Member.Pat.Guarantor=hx834_Member.Pat.PatNum;
						Patients.Update(hx834_Member.Pat,patientOldMember);
						PatientFor834Import patientFor834ImportLimited = new PatientFor834Import(hx834_Member.Pat);
						int patIdx=listPatientsFor834ImportsLimited.BinarySearch(patientFor834ImportLimited);//Preserve sort order by locating the index in which to insert the newly added patient.
						int insertIdx=(patIdx>=0) ? patIdx : ~patIdx;//Not in the list as a rule: then BinarySearch() returns the bitwise complement. A member without a birth date matches nobody, but the list can have somebody like it.
						listPatientsFor834ImportsLimited.Insert(insertIdx,patientFor834ImportLimited);
						SecurityLogs.MakeLogEntry(EnumPermType.PatientCreate,hx834_Member.Pat.PatNum,"Created from Import Ins Plans 834.",LogSources.InsPlanImport834);
						isMemberImported=true;
						importInsurancePlansReturnData.createdPatsCount++;
					}
					else if(hx834_Member.Pat.PatNum==0 && !doCreatePatient) {
						importInsurancePlansReturnData.skippedPatsCount++;
					}
					else {//member.Pat.PatNum!=0
						PatientFor834Import patientFor834ImportDb=listPatientsFor834ImportsLimited.FirstOrDefault(x => x.PatNum==hx834_Member.Pat.PatNum);//Locate by PatNum, in case user selected manually.
						if(patientFor834ImportDb==null && OpenPmsDentalBusiness.Api.PatientsArea.MemberMatches.IsOn()) {//PLAIN-READS: only the one whom the user chose
							Patient patientChosen=Patients.GetPat(hx834_Member.Pat.PatNum);
							if(patientChosen!=null && patientChosen.PatStatus!=PatientStatus.Deleted) {
								listPatientsFor834ImportsLimited.Add(new PatientFor834Import(patientChosen));
								listPatientsFor834ImportsLimited.Sort();
							}
						}
						else if(patientFor834ImportDb==null) {
							listPatientsFor834ImportsLimited=Patients.GetAllPatsFor834Imports();
							listPatientsFor834ImportsLimited.Sort();
						}
						patientFor834ImportDb=listPatientsFor834ImportsLimited.FirstOrDefault(x => x.PatNum==hx834_Member.Pat.PatNum);//If its still null, the patient really doesn't exist in the DB.
						if(patientFor834ImportDb!=null) {
							Patient patientDB = Patients.GetPat(patientFor834ImportDb.PatNum);
							hx834_Member.MergePatientIntoDbPatient(patientDB);//Also updates the patient to the database and makes log entry.
							listPatientsFor834ImportsLimited.Remove(patientFor834ImportDb);//Remove patient from list so we can add it back in the correct location (in case name or bday changed).
							int patIdx=listPatientsFor834ImportsLimited.BinarySearch(patientFor834ImportDb);//Preserve sort order by locating the index in which to insert the newly added patient.
																													//patIdx could be positive if the user manually selected a patient when there were multiple matches found.
																													//If patIdx is negative, then according to MSDN, the index returned by BinarySearch() is a "bitwise compliment".
																													//If there were mult instances of patDb BinarySearch() would return 0, which should not be complimented (OutOfRangeException)
							int insertIdx=(patIdx>=0)?patIdx:~patIdx;
							listPatientsFor834ImportsLimited.Insert(insertIdx,patientFor834ImportDb);
							isMemberImported=true;
							importInsurancePlansReturnData.updatedPatsCount++;
						}
					}
					if(isMemberImported && hx834_Member.IsEmailLeftOut) {
						importInsurancePlansReturnData.emailsLeftOutCount++;
					}
					if(isMemberImported) {
						Employer employerLocal=doCreateEmployer ? GetOrCreateEmployer834(hx834_Member,importInsurancePlansReturnData) : null;
						//A list of pat plans that should be removed. Only after going through the list of health coverages do we actually drop the plans.
						//Fill this list once and mark all plans to be removed. As the plans appear in the 834, they will be removed from the list.
						bool isCoverageChanged=false;//added or dropped: the patient's appointments get their plans
						List<PatPlan> listPatPlansNumsToRemove=(doDropExistingInsurance ? PatPlans.Refresh(hx834_Member.Pat.PatNum) : new List<PatPlan>());
						//Import insurance changes for patient.
						for(int k = 0;k<hx834_Member.ListHealthCoverage.Count;k++) {
							Hx834_HealthCoverage hx834_HealthCoverage=hx834_Member.ListHealthCoverage[k];
							if(k > 0) {
								rowIndex++;
							}
							List<Carrier> listCarriers=Carriers.GetByNameAndTin(hx834_Tran.Payer.Name,hx834_Tran.Payer.IdentificationCode);
							if(listCarriers.Count==0) {
								Carrier carrier=new Carrier();
								carrier.CarrierName=hx834_Tran.Payer.Name;
								carrier.TIN=hx834_Tran.Payer.IdentificationCode;
								Carriers.Insert(carrier);
								DataValid.SetInvalid(InvalidType.Carriers);
								listCarriers.Add(carrier);
								SecurityLogs.MakeLogEntry(EnumPermType.CarrierCreate,0,"Carrier '"+carrier.CarrierName
									+"' created from Import Ins Plans 834.",LogSources.InsPlanImport834);
								importInsurancePlansReturnData.createdCarrierCount++;
							}
							//Update insurance plans.  Match based on carrier and SubscriberId. If the maintenance type code is 002 drop the matching
							//ins plan.
							bool is834ExplicitlyDropping=(hx834_HealthCoverage.HealthCoverage.MaintenanceTypeCode=="002");
							//The insPlanNew will only be inserted if necessary.  Created temporarily in order to determine if insert is needed.
							InsPlan insPlanNew=InsertOrUpdateInsPlan(null,hx834_Member,listCarriers[0],employerLocal,false,doCreateEmployer);
							//Since the insurance plans in the 834 do not include very much information, it is likely that many patients will share the same exact plan.
							//We look for an existing plan being used by any other patinents which match the fields we typically import.
							List<InsPlan> listInsPlans=InsPlans.GetAllByCarrierNum(listCarriers[0].CarrierNum);
							Family family=Patients.GetFamily(hx834_Member.Pat.PatNum);
							List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
							List<PatPlan> listPatPlans=PatPlans.Refresh(hx834_Member.Pat.PatNum);
							List<InsPlan> listInsPlansUpdated=new List<InsPlan>();
							List<InsSub> listInsSubsUpdated=new List<InsSub>();
							List<PatPlan> listPatPlansUpdated=new List<PatPlan>();
							//Get InsPlans for listInsSubs so we can check the Carrier name. Limits Db calls.
							List<InsPlan> listInsPlansForSubs=InsPlans.GetByInsSubs(listInsSubs.Select(x=>x.InsSubNum).ToList());
							//According to section 1.4.3 of the standard, the preferred method of matching a dependent to a subscriber is to use the subscriberId.
							List<InsSub> listInsSubsMatching=listInsSubs.FindAll(x => x.SubscriberID.Trim()==hx834_Member.SubscriberId.Trim()
								&& Carriers.GetCarrier(listInsPlansForSubs.First(y => y.PlanNum==x.PlanNum).CarrierNum).CarrierName.Trim().ToLower()
									==hx834_Tran.Payer.Name.Trim().ToLower());
							InsSub insSubMatch=GetInsSubMatching834(listInsSubsMatching,listPatPlans,listInsPlansForSubs,insPlanNew);
							PatPlan patPlanMatch=insSubMatch==null ? null : PatPlans.GetFromList(listPatPlans,insSubMatch.InsSubNum);
							InsPlan insPlanOfSub=listInsPlansForSubs.Find(x => x.PlanNum==insSubMatch?.PlanNum);
							List<string> listContradictions=insPlanOfSub==null ? new List<string>() : GetContradictions834(insPlanOfSub,insPlanNew);
							if(listContradictions.Count>0) {
								//RULES-B, B8 (docs/specs/inventory-answers.md): staff decide. No plan is made, and the patient's coverage stays as it is.
								string contradiction=hx834_Member.Pat.GetNameLF()+", "+hx834_Tran.Payer.Name+": "+string.Join("; ",listContradictions);
								if(!importInsurancePlansReturnData.listContradictions.Contains(contradiction)) {//once for two coverages of one member
									importInsurancePlansReturnData.listContradictions.Add(contradiction);
								}
								if(patPlanMatch!=null) {
									listPatPlansNumsToRemove.RemoveAll(x => x.PatPlanNum==patPlanMatch.PatPlanNum);
								}
								continue;
							}
							InsPlan insPlanMatch=GetInsPlanMatching834(listInsPlans,insPlanNew,insPlanOfSub);
							if(is834ExplicitlyDropping) {//Dropping plan.
								if(patPlanMatch==null) {
									//Nothing to do.  The plan either never existed or is already dropped.
									continue;
								}
								//The plan the patient is on. insPlanMatch can be another one, or null.
								DropPlan(patPlanMatch,insPlanOfSub,insSubMatch,listCarriers[0]);
								isCoverageChanged=true;
								importInsurancePlansReturnData.droppedPatPlanCount++;
							}
							else {//Not dropping plan per 834. Update or Insert the plan.
								bool isInsPlanUpdate=insPlanMatch!=null;//InsPlan actually exists, so the plan itself is just updating.
								insPlanMatch=InsertOrUpdateInsPlan(insPlanMatch,hx834_Member,listCarriers[0],employerLocal,doCreateEmployer: doCreateEmployer);
								if(isInsPlanUpdate && !listInsPlansUpdated.Contains(insPlanMatch)) {
									listInsPlansUpdated.Add(insPlanMatch);
									importInsurancePlansReturnData.updatedInsPlanCount++;
								}
								else {
									importInsurancePlansReturnData.createdInsPlanCount++;
								}
								bool isInsSubUpdate=insSubMatch!=null;//InsSub actually exists, so the ins sub itself is just updating.
								insSubMatch=InsertOrUpdateInsSub(insSubMatch,insPlanMatch,hx834_Member,hx834_HealthCoverage,listCarriers[0]);
								if(isInsSubUpdate && !listInsSubsUpdated.Contains(insSubMatch)) {
									listInsSubsUpdated.Add(insSubMatch);
									importInsurancePlansReturnData.updatedInsSubCount++;
								}
								else {
									importInsurancePlansReturnData.createdInsSubCount++;
								}
								bool isPatPlanUpdate=patPlanMatch!=null;//PatPlan actually exists, so the pat plan itself is just updating.
								patPlanMatch=InsertOrUpdatePatPlan(patPlanMatch,insSubMatch,insPlanMatch,hx834_Member,listCarriers[0],listPatPlans);
								isCoverageChanged|=!isPatPlanUpdate;
								if(isPatPlanUpdate && !listPatPlansUpdated.Contains(patPlanMatch)) {
									listPatPlansUpdated.Add(patPlanMatch);
									importInsurancePlansReturnData.updatedPatPlanCount++;
								}
								else {
									importInsurancePlansReturnData.createdPatPlanCount++;
								}
								//We know this plan appears in the 834. If the user is dropping all patient plans, remove this from the list so it
								//does not get removed. 
								listPatPlansNumsToRemove.RemoveAll(x => x.PatPlanNum==patPlanMatch.PatPlanNum);
							}
						}//end loop k
						 //Drop patient plans that were marked to be dropped. This list will only contain something if doDropExistingPlans was marked as
						 //true.
						if(doDropExistingInsurance && !listPatPlansNumsToRemove.IsNullOrEmpty()) {
							List<InsSub> listInsSubsForLog=InsSubs.GetMany(listPatPlansNumsToRemove.Select(x => x.InsSubNum).ToList());
							List<InsPlan> listInsPlansForLog=InsPlans.GetPlans(listInsSubsForLog.Select(x => x.PlanNum).ToList());
							for(int p=0;p<listPatPlansNumsToRemove.Count;p++){
								InsSub insSub=listInsSubsForLog.FirstOrDefault(x => x.InsSubNum==listPatPlansNumsToRemove[p].InsSubNum);
								InsPlan insPlan=listInsPlansForLog.FirstOrDefault(x => x.PlanNum==insSub.PlanNum);
								Carrier carrier=Carriers.GetFirstOrDefault(x => x.CarrierNum==insPlan.CarrierNum);
								DropPlan(listPatPlansNumsToRemove[p],insPlan,insSub,carrier);
								isCoverageChanged=true;
								importInsurancePlansReturnData.droppedPatPlanCount++;
							}
						}
						if(isCoverageChanged) {//api-insurance-setup.md, bug 48
							AppointmentL.TrySave(null,() => Appointments.UpdateInsPlansForPat(hx834_Member.Pat.PatNum));
						}
						//Remove the member from the X834.
						listImportedSegments.AddRange(GetSegments834(x834,hx834_Tran,j));
					}
					rowIndex++;
				}//end loop j
			}//end loop i
			if(listImportedSegments.Count > 0 && importInsurancePlansReturnData.skippedPatsCount > 0) {//Some patients imported, while others did not.
				if(MoveFileToArchiveFolder(x834)) {
					//Save the unprocessed members back to the import directory, so the user can try to import them again.
					File.WriteAllText(x834.FilePath,x834.ReconstructRaw(listImportedSegments));
				}
			}
			else if(listImportedSegments.Count > 0) {//All patinets imported.
				MoveFileToArchiveFolder(x834);
			}
			else if(importInsurancePlansReturnData.skippedPatsCount > 0) {//No patients imported.  All patients were skipped.
																		 //Leave the raw file unaltered and where it is, so it can be processed again.
			}
			return importInsurancePlansReturnData;
		}

		///<summary>The segments of a transaction's member, which are left out of the file once the member is imported.</summary>
		private static List<int> GetSegments834(X834 x834,Hx834_Tran hx834_Tran,int indexMember) {
			int segIndex=hx834_Tran.ListMembers[indexMember].MemberLevelDetail.SegmentIndex;
			int endSegIndex=0;
			if(indexMember<hx834_Tran.ListMembers.Count-1) {
				endSegIndex=hx834_Tran.ListMembers[indexMember+1].MemberLevelDetail.SegmentIndex-1;
			}
			else {
				X12Segment x12Segment=x834.GetNextSegmentById(segIndex+1,"SE");//SE segment is required.
				endSegIndex=x12Segment.SegmentIndex-1;
			}
			return Enumerable.Range(segIndex,Math.Max(0,endSegIndex-segIndex+1)).ToList();
		}

		///<summary>The plan that the 834 means, or null. insPlanNew has what the file says and the defaults of a new plan. The plan the subscription is on
		///(insPlanOfSub, null without one) comes first when nothing the file says differs from it, whatever else was edited in the program: fee
		///schedule, plan type, note. Else a plan of the carrier that has it all; else one that only lacks the filing code or the employer. The
		///import fills those two in.</summary>
		public static InsPlan GetInsPlanMatching834(List<InsPlan> listInsPlans,InsPlan insPlanNew,InsPlan insPlanOfSub=null) {
			if(insPlanOfSub!=null && GetContradictions834(insPlanOfSub,insPlanNew).Count==0) {
				return insPlanOfSub;
			}
			return listInsPlans.Find(x => IsInsPlanMatching834(x,insPlanNew,isBlankAllowed:false))
				??listInsPlans.Find(x => IsInsPlanMatching834(x,insPlanNew,isBlankAllowed:true));
		}

		///<summary>What the file (insPlanNew) says of the plan that differs from the plan of the patient's subscription, each with both values for staff.
		///What the file leaves out differs from nothing, and a plan without a filing code or employer gets the file's. Two employers of the same name
		///are the same one.</summary>
		public static List<string> GetContradictions834(InsPlan insPlanOfSub,InsPlan insPlanNew) {
			List<string> listContradictions=new List<string>();
			string groupNum=(insPlanOfSub.GroupNum??"").Trim();
			string groupNumNew=(insPlanNew.GroupNum??"").Trim();
			if(groupNumNew!="" && groupNumNew!=groupNum) {
				listContradictions.Add(GetContradictionText834("group number",groupNum,groupNumNew));
			}
			if(insPlanOfSub.FilingCode!=insPlanNew.FilingCode && insPlanOfSub.FilingCode!=0 && insPlanNew.FilingCode!=0) {
				listContradictions.Add(GetContradictionText834("filing code",InsFilingCodes.GetOne(insPlanOfSub.FilingCode)?.Descript,
					InsFilingCodes.GetOne(insPlanNew.FilingCode)?.Descript));
			}
			if(insPlanOfSub.EmployerNum!=insPlanNew.EmployerNum && insPlanOfSub.EmployerNum!=0 && insPlanNew.EmployerNum!=0) {
				string employer=Employers.GetName(insPlanOfSub.EmployerNum).Trim();
				string employerNew=Employers.GetName(insPlanNew.EmployerNum).Trim();
				if(employer=="" || !employer.Equals(employerNew,StringComparison.CurrentCultureIgnoreCase)) {
					listContradictions.Add(GetContradictionText834("employer",employer,employerNew));
				}
			}
			return listContradictions;
		}

		private static string GetContradictionText834(string what,string valuePlan,string valueFile) {
			string none=Lan.g("FormEtrans834Preview","none");
			return Lan.g("FormEtrans834Preview",what)+" "+(string.IsNullOrEmpty(valuePlan) ? none : valuePlan)
				+" ("+Lan.g("FormEtrans834Preview","in the file")+" "+(string.IsNullOrEmpty(valueFile) ? none : valueFile)+")";
		}

		///<summary>Of the family's subscriptions with the file's subscriber ID and carrier, the one the 834 means, or null: one that covers this patient
		///first, and of those one whose plan does not differ from the file. A family can keep an older subscription with the same ID.</summary>
		public static InsSub GetInsSubMatching834(List<InsSub> listInsSubs,List<PatPlan> listPatPlans,List<InsPlan> listInsPlans,InsPlan insPlanNew) {
			return listInsSubs.OrderByDescending(x => listPatPlans.Exists(y => y.InsSubNum==x.InsSubNum))
				.ThenByDescending(x => listInsPlans.Exists(y => y.PlanNum==x.PlanNum && GetContradictions834(y,insPlanNew).Count==0))
				.FirstOrDefault();
		}

		private static bool IsInsPlanMatching834(InsPlan insPlan,InsPlan insPlanNew,bool isBlankAllowed) {
			InsPlan insPlanCompare=insPlanNew.Copy();
			//Set these equal so that AreEqualValue() will ignore them. We do not know the PlanNum, and the others are never in the file.
			insPlanCompare.PlanNum=insPlan.PlanNum;
			insPlanCompare.RxBIN=insPlan.RxBIN;
			insPlanCompare.CanadianDiagnosticCode=insPlan.CanadianDiagnosticCode;
			insPlanCompare.CanadianInstitutionCode=insPlan.CanadianInstitutionCode;
			insPlanCompare.SopCode=insPlan.SopCode;
			if(isBlankAllowed && insPlan.FilingCode==0) {
				insPlanCompare.FilingCode=0;
			}
			if(isBlankAllowed && insPlan.EmployerNum==0) {
				insPlanCompare.EmployerNum=0;
			}
			return InsPlans.AreEqualValue(insPlan,insPlanCompare);
		}

		///<summary>Drops the given patplan. Makes a security log.</summary>
		private static void DropPlan(PatPlan patPlan,InsPlan insPlan,InsSub insSub,Carrier carrier) {
			//This code mimics the behavior of FormInsPlan.butDrop_Click(), except here we do not care if there are claims for this plan today.
			//We need this feature to be as streamlined as possible so that it might become an automated process later.
			//Testing for claims on today's date does not seem that useful anyway, or at least not as useful as checking for any claims
			//associated to the plan, instead of just today's date.
			PatPlans.Delete(patPlan.PatPlanNum);//Estimates recomputed within Delete()
			SecurityLogs.MakeLogEntry(EnumPermType.InsPlanDropPat,patPlan.PatNum,
				"Insurance plan dropped from patient for carrier '"+carrier?.CarrierName+"' "+PatPlans.GetPlanNumLogText(insPlan.PlanNum)+" and groupnum "
				+"'"+insPlan.GroupNum+"' and subscriber ID '"+insSub.SubscriberID+"' "
				+"from Import Ins Plans 834.",insPlan.PlanNum,LogSources.InsPlanImport834,insPlan.SecDateTEdit);
		}

		///<summary>For the given x834, tries to move the file to the archive folder. Will return if this succeeded or not.</summary>
		private static bool MoveFileToArchiveFolder(X834 x834) {
			string dir=Path.GetDirectoryName(x834.FilePath);
			string dirArchive=ODFileUtils.CombinePaths(dir,"Archive");
			if(!Directory.Exists(dirArchive)) {
				try{
					Directory.CreateDirectory(dirArchive);
				}
				catch(Exception ex){
					if(!ODBuild.IsUnitTest) {
						MessageBox.Show(Lan.g("FormEtrans834Preview","Failed to move file")+" '"+x834.FilePath+"' "
							+Lan.g("FormEtrans834Preview","to archive, probably due to a permission issue.")+"  "+ex.Message);
					}
					return false;
				}
			}
			string destPathBasic=ODFileUtils.CombinePaths(dirArchive,Path.GetFileName(x834.FilePath));
			string destPathExt=Path.GetExtension(destPathBasic);
			string destPathBasicRoot=destPathBasic.Substring(0,destPathBasic.Length-destPathExt.Length);
			string destPath=destPathBasic;
			int attemptCount=1;
			while(File.Exists(destPath)) {
				attemptCount++;
				destPath=destPathBasicRoot+"_"+attemptCount+destPathExt;
			}
			try {
				File.Move(x834.FilePath,destPath);
			}
			catch(Exception ex) {
				if(!ODBuild.IsUnitTest) {
					MessageBox.Show(Lan.g("FormEtrans834Preview","Failed to move file")+" '"+x834.FilePath+"' "
						+Lan.g("FormEtrans834Preview","to archive, probably due to a permission issue.")+"  "+ex.Message);
				}
				return false;
			}
			return true;
		}

		///<summary>For the given information creates an insurance plan if insPlan is null. If one is passed in, it updates the plan. Returns the
		///inserted/updated InsPlan object. localEmployer can be null.</summary>
		private static InsPlan InsertOrUpdateInsPlan(InsPlan insPlan,Hx834_Member hx834_Member,Carrier carrier,Employer employerLocal,bool isInsertAllowed=true,bool doCreateEmployer=false) {
			//The code below mimics how insurance plans are created in ContrFamily.ToolButIns_Click().
			if(insPlan!=null){
				InsPlan insPlanOld=insPlan.Copy();
				if(hx834_Member.InsFiling!=null) {
					insPlan.FilingCode=hx834_Member.InsFiling.InsFilingCodeNum;
				}
				if(!string.IsNullOrWhiteSpace(hx834_Member.GroupNum)) {//a file without one does not empty the plan's
					insPlan.GroupNum=hx834_Member.GroupNum;
				}
				if(doCreateEmployer && employerLocal!=null && insPlan.EmployerNum==0) {
					insPlan.EmployerNum=employerLocal.EmployerNum;
				}
				if(OpenPmsDentalBusiness.Crud.InsPlanCrud.UpdateComparison(insPlan,insPlanOld)) {
					InsPlans.Update(insPlan,insPlanOld);
					InsBlueBooks.UpdateByInsPlan(insPlan);//Update insbluebook entries for insplan because GroupNum has changed.
					SecurityLogs.MakeLogEntry(EnumPermType.InsPlanEdit,0,"Insurance plan for carrier '"+carrier.CarrierName+"' and groupnum "
						+"'"+insPlan.GroupNum+"' edited from Import Ins Plans 834.",insPlan.PlanNum,LogSources.InsPlanImport834,insPlanOld.SecDateTEdit);
				}
				return insPlan;
			}
			insPlan=new InsPlan();
			if(hx834_Member.InsFiling!=null) {
				insPlan.FilingCode=hx834_Member.InsFiling.InsFilingCodeNum;
			}
			insPlan.GroupName="";
			insPlan.GroupNum=hx834_Member.GroupNum;
			insPlan.PlanNote="";
			insPlan.FeeSched=0;
			insPlan.PlanType="";
			insPlan.ClaimFormNum=PrefC.GetLong(PrefName.DefaultClaimForm);
			insPlan.UseAltCode=false;
			insPlan.ClaimsUseUCR=false;
			insPlan.CopayFeeSched=0;
			insPlan.EmployerNum=0;
			if(doCreateEmployer && employerLocal!=null) {
				insPlan.EmployerNum=employerLocal.EmployerNum;
			}
			insPlan.CarrierNum=carrier.CarrierNum;
			insPlan.AllowedFeeSched=0;
			insPlan.TrojanID="";
			insPlan.DivisionNo="";
			insPlan.IsMedical=false;
			insPlan.DentaideCardSequence=0;
			insPlan.ShowBaseUnits=false;
			insPlan.CodeSubstNone=false;
			insPlan.IsHidden=false;
			insPlan.MonthRenew=0;
			insPlan.FilingCodeSubtype=0;
			insPlan.CanadianPlanFlag="";
			insPlan.CobRule=EnumCobRule.Basic;
			insPlan.HideFromVerifyList=false;
			if(isInsertAllowed) {
				InsPlans.Insert(insPlan);
				SecurityLogs.MakeLogEntry(EnumPermType.InsPlanCreate,0,"Insurance plan for carrier '"+carrier.CarrierName+"' and groupnum "
					+"'"+insPlan.GroupNum+"' created from Import Ins Plans 834.",insPlan.PlanNum,LogSources.InsPlanImport834,
					DateTime.MinValue); //new insplan, no date needed
			}
			return insPlan;
		}

		///<summary>For the given information creates an insSub if insSub is null. If one is passed in, it updates the InsSub. Returns the
		///inserted/updated InsSub object.</summary>
		private static InsSub InsertOrUpdateInsSub(InsSub insSub,InsPlan insPlan,Hx834_Member hx834_Member,Hx834_HealthCoverage hx834_HealthCoverage,Carrier carrier) {
			if(insSub==null) {
				insSub=new InsSub();
				insSub.PlanNum=insPlan.PlanNum;
				//According to section 1.4.3 of the 834 standard, subscribers must be sent in the 834 before dependents.
				//This requirement facilitates easier linking of dependents to their subscribers.
				//Since we were not able to locate a subscriber within the family above, we can safely assume that the insurance plan in the 834
				//is for the subscriber.  Thus we can set the Subscriber PatNum to the same PatNum as the patient.
				insSub.Subscriber=hx834_Member.Pat.PatNum;
				insSub.SubscriberID=hx834_Member.SubscriberId;
				insSub.ReleaseInfo=hx834_Member.IsReleaseInfo;
				insSub.AssignBen=PrefC.GetBool(PrefName.InsDefaultAssignBen);
				insSub.DateEffective=hx834_HealthCoverage.DateEffective;
				insSub.DateTerm=hx834_HealthCoverage.DateTerm;
				InsSubs.Insert(insSub);
				SecurityLogs.MakeLogEntry(EnumPermType.InsPlanCreateSub,insSub.Subscriber,
					"Insurance subscriber created for carrier '"+carrier.CarrierName+"' and groupnum "
					+"'"+insPlan.GroupNum+"' and subscriber ID '"+insSub.SubscriberID+"' "
					+"from Import Ins Plans 834.",insPlan.PlanNum,LogSources.InsPlanImport834,DateTime.MinValue);
				return insSub;
			}
			InsSub insSubOld=insSub.Copy();
			insSub.DateEffective=hx834_HealthCoverage.DateEffective;
			insSub.DateTerm=hx834_HealthCoverage.DateTerm;
			insSub.ReleaseInfo=hx834_Member.IsReleaseInfo;
			if(OpenPmsDentalBusiness.Crud.InsSubCrud.UpdateComparison(insSub,insSubOld)) {
				InsSubs.Update(insSub);
				SecurityLogs.MakeLogEntry(EnumPermType.InsPlanEditSub,insSub.Subscriber,
					"Insurance subscriber edited for carrier '"+carrier.CarrierName+"' and groupnum "
					+"'"+insPlan.GroupNum+"' and subscriber ID '"+insSub.SubscriberID+"' "
					+"from Import Ins Plans 834.",insPlan.PlanNum,LogSources.InsPlanImport834,insSubOld.SecDateTEdit);
			}
			return insSub;
		}

		///<summary>For the given information creates an patPlan if patPlan is null. If one is passed in, it updates the patPlan. Returns the
		///inserted/updated patPlan object.</summary>
		private static PatPlan InsertOrUpdatePatPlan(PatPlan patPlan,InsSub insSub,InsPlan insPlan,Hx834_Member hx834_Member,
			Carrier carrier,List <PatPlan> listPatPlansOther)
		{
			if(patPlan!=null){
				PatPlan patPlanOld=patPlan.Copy();
				patPlan.Relationship=hx834_Member.PlanRelat;
				if(OpenPmsDentalBusiness.Crud.PatPlanCrud.UpdateComparison(patPlan,patPlanOld)) {
					SecurityLogs.MakeLogEntry(EnumPermType.InsPlanEdit,patPlan.PatNum,"Insurance plan relationship changed from "
						+patPlanOld.Relationship+" to "+patPlan.Relationship+" for carrier '"+carrier.CarrierName+"' and groupnum "
						+"'"+insPlan.GroupNum+"' from Import Ins Plans 834.",insPlan.PlanNum,LogSources.InsPlanImport834,insPlan.SecDateTEdit);
					PatPlans.Update(patPlan);
				}
				return patPlan;
			}
			patPlan=new PatPlan();
			patPlan.Ordinal=0;
			for(int p=0;p<listPatPlansOther.Count;p++) {
				if(listPatPlansOther[p].Ordinal > patPlan.Ordinal) {
					patPlan.Ordinal=listPatPlansOther[p].Ordinal;
				}
			}
			patPlan.Ordinal++;//Greatest ordinal for patient.
			patPlan.PatNum=hx834_Member.Pat.PatNum;
			patPlan.InsSubNum=insSub.InsSubNum;
			patPlan.Relationship=hx834_Member.PlanRelat;
			if(hx834_Member.PlanRelat!=Relat.Self) {
				//This is not needed yet.  If we do this in the future, then we need to mimic the Move tool in the Family module.
				//member.Pat.Guarantor=insSubMatch.Subscriber;
				//Patient memberPatOld=member.Pat.Copy();
				//Patients.Update(member.Pat,memberPatOld);
			}
			PatPlans.Insert(patPlan);
			SecurityLogs.MakeLogEntry(EnumPermType.InsPlanAddPat,patPlan.PatNum,
				"Insurance plan added to patient for carrier '"+carrier.CarrierName+"' and groupnum "
				+"'"+insPlan.GroupNum+"' and subscriber ID '"+insSub.SubscriberID+"' "
				+"from Import Ins Plans 834.",insPlan.PlanNum,LogSources.InsPlanImport834,insPlan.SecDateTEdit);

			return patPlan;
		}
		#endregion

		public class ImportInsurancePlansReturnData{
			public int createdPatsCount;
			public int updatedPatsCount;
			public int skippedPatsCount;
			public int createdCarrierCount;
			public int createdInsPlanCount;
			public int updatedInsPlanCount;
			public int createdInsSubCount;
			public int updatedInsSubCount;
			public int createdPatPlanCount;
			public int droppedPatPlanCount;
			public int updatedPatPlanCount;
			public int createdEmployerCount;
			///<summary>Members whose e-mail address was left out because another patient's chart has it.</summary>
			public int emailsLeftOutCount;
			///<summary>RULES-B, B8: a line for staff for each patient whose plan differs from the file, with the patient's name: never for a log.</summary>
			public List<string> listContradictions=new List<string>();
			///<summary>MA-ROUTE-INS: a line for staff for each member the OpenPMS API refused, with the patient's name: never for a log.</summary>
			public List<string> listRefused=new List<string>();
			///<summary>MA-ROUTE-INS: the API did not answer, so the members left stay in the file.</summary>
			public bool isStopped;

			///<summary>A line for staff for each payer of the file without a name.</summary>
			public List<string> listPayersRefused=new List<string>();

			///<summary>The employers of each name in the file, looked up once: every member of a file can have the same.</summary>
			public Dictionary<string,List<Employer>> dictEmployers=new Dictionary<string,List<Employer>>(StringComparer.OrdinalIgnoreCase);

			public void AddPayerRefused(string taxId,int countMembers) {
				string payer=string.IsNullOrWhiteSpace(taxId) ? Lan.g("FormEtrans834Preview","A payer without a tax ID") : Lan.g("FormEtrans834Preview","The payer with tax ID")+" "+taxId;
				listPayersRefused.Add(payer+": "+countMembers+" "+Lan.g("FormEtrans834Preview","members"));
			}

			///<summary>The part of the import's result about listPayersRefused, or "".</summary>
			public string GetPayersRefusedText() {
				if(listPayersRefused.Count==0) {
					return "";
				}
				return "\r\n\r\n"+Lan.g("FormEtrans834Preview","The file does not name these insurance companies, so their members were not imported. They stay in the file. Ask who sent it for a file with "
					+"the company's name:")+"\r\n"+string.Join("\r\n",listPayersRefused);
			}

			///<summary>The part of the import's result about listRefused, or "".</summary>
			public string GetRefusedText() {
				if(listRefused.Count==0) {
					return "";
				}
				return "\r\n\r\n"+Lan.g("FormEtrans834Preview","These patients were not imported. They stay in the file, to be imported again:")+"\r\n"
					+string.Join("\r\n",listRefused);
			}
			public StringBuilder stringBuilderErrorMessages;

			///<summary>The part of the import's result about listContradictions, or "".</summary>
			public string GetContradictionsText() {
				if(listContradictions.Count==0) {
					return "";
				}
				return "\r\n\r\n"+Lan.g("FormEtrans834Preview","The file differs from the insurance plan of these patients. Their insurance was not changed. Check it, and change "
					+"the plan in the Family module if the file is right:")+"\r\n"+string.Join("\r\n",listContradictions);
			}
		}
	}
}
