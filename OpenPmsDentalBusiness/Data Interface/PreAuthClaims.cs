// A preauthorization claim made the way the Treatment Plan module's PreAuthorization button makes it (ControlTreat.ToolBarMainPreAuth_Click): the
// claim, a preauth claimproc and estimate per procedure, the codes' default claim notes. Shared by the Chart's "Create Preauth Now" (PreAuthL, which
// then opens Edit Claim) and the predeterminations the program makes by itself (PREDET-2, docs/specs/predetermination-decision.md, section 3), which
// open no window. The checks that stop the button come back as a reason, with the OpenPMS API's reason code for the program's report of a
// predetermination not sent (PREDET-4); the one question the button asks ($0 procedures, Warn) goes to the caller.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Workflow;

namespace OpenPmsDentalBusiness {
	///<summary>What PreAuthClaims.Create did: the claim, or the reason it made none; and the procedures left for another preauthorization (Canada:
	///seven per preauthorization).</summary>
	public sealed class PreAuthClaimResult {
		public Claim? Claim { get; set; }
		///<summary>Why no claim was made, in the button's words. "" when one was made, or when the caller's question was answered no.</summary>
		public string Reason { get; set; }="";
		///<summary>The same as the OpenPMS API's reason (PredetReasons, PREDET-4), for the predeterminations the program makes: "" when Reason is "".</summary>
		public string ReasonCode { get; set; }="";
		///<summary>Procedures not put in this preauthorization (more than seven in Canada): they wait for the next.</summary>
		public List<long> ListProcNumsLeft { get; set; }=new List<long>();
		///<summary>True when the caller's question ($0 procedures) was answered no.</summary>
		public bool IsCancelled { get; set; }
		///<summary>READS-SETUP: the OpenPMS API was told that the provider ticked the procedures, and its line in the Audit Trail says so.</summary>
		public bool IsTickedToldToApi { get; set; }
		///<summary>PREDET-SERVER: for the procedures the provider ticked, none was made because another is at them: a record that is just being saved (record_busy), or the server, which by now sends or leaves it to the program
		///(claims_owned_by_program). Nobody is told, and nothing is reported as not sent.</summary>
		public bool IsAnotherAtIt { get; set; }
	}

	public static class PreAuthClaims {
		public const int CANADA_MAX_PROCS=7;

		///<summary>The reason the button would stop before it makes anything, from the practice's setup: "" when it would go on.</summary>
		public static string GetClearinghouseProblem(long clearinghouseDefaultDent,bool isMedicalShown,long clearinghouseDefaultMed) {
			return GetClearinghouseCheck(clearinghouseDefaultDent,isMedicalShown,clearinghouseDefaultMed).Text;
		}

		///<summary>GetClearinghouseProblem with the OpenPMS API's reason (PREDET-4). Pure.</summary>
		public static PredetCheck GetClearinghouseCheck(long clearinghouseDefaultDent,bool isMedicalShown,long clearinghouseDefaultMed) {
			if(clearinghouseDefaultDent==0) {
				return new PredetCheck(PredetReasons.NO_CLEARINGHOUSE,Lans.g("ContrTreat","No default dental clearinghouse defined."));
			}
			if(isMedicalShown && clearinghouseDefaultMed==0) {
				return new PredetCheck(PredetReasons.NO_CLEARINGHOUSE,Lans.g("ContrTreat","No default medical clearinghouse defined."));
			}
			return PredetCheck.None;
		}

		///<summary>The button's checks of the procedures, in its order: "Do not bill to ins", the clinic (with clinics) and the place of service (with
		///public health shown), then $0 procedures when the practice blocks them. "" when none stops it. Pure.</summary>
		public static string GetProcedureProblem(List<Procedure> listProcedures,Func<Procedure,bool> funcIsNoBillIns,bool hasClinics,bool isPublicHealthHidden,
			ClaimZeroDollarProcBehavior claimZeroDollarProcBehavior)
		{
			return GetProcedureCheck(listProcedures,funcIsNoBillIns,hasClinics,isPublicHealthHidden,claimZeroDollarProcBehavior).Text;
		}

		///<summary>GetProcedureProblem with the OpenPMS API's reason (PREDET-4); no procedure left treatment planned is NOT_TREATMENT_PLANNED, which
		///is not reported. Pure.</summary>
		public static PredetCheck GetProcedureCheck(List<Procedure> listProcedures,Func<Procedure,bool> funcIsNoBillIns,bool hasClinics,bool isPublicHealthHidden,
			ClaimZeroDollarProcBehavior claimZeroDollarProcBehavior)
		{
			if(listProcedures.Count==0) {
				return new PredetCheck(PredetReasons.NOT_TREATMENT_PLANNED,Lans.g("PreAuthL","The procedures are no longer treatment planned."));
			}
			if(listProcedures.Any(x => funcIsNoBillIns(x))) {
				return new PredetCheck(PredetReasons.DO_NOT_BILL_TO_INSURANCE,
					Lans.g("ContrTreat","Not allowed to send procedures to insurance that are marked 'Do not bill to ins'."));
			}
			for(int i=1;i<listProcedures.Count;i++) {
				if(hasClinics && listProcedures[0].ClinicNum!=listProcedures[i].ClinicNum) {
					return new PredetCheck(PredetReasons.MIXED_CLINICS,Lans.g("ContrTreat","All procedures do not have the same clinic."));
				}
				if(!isPublicHealthHidden && listProcedures[i].PlaceService!=listProcedures[0].PlaceService) {
					return new PredetCheck(PredetReasons.MIXED_PLACES_OF_SERVICE,Lans.g("ContrTreat","All procedures do not have the same place of service."));
				}
			}
			if(claimZeroDollarProcBehavior==ClaimZeroDollarProcBehavior.Block && listProcedures.Any(x => CompareDouble.IsZero(x.ProcFee))) {
				return new PredetCheck(PredetReasons.ZERO_FEE,Lans.g("ContrTreat","You can't make a claim for a $0 procedure."));
			}
			return PredetCheck.None;
		}

		private static void SetCheck(PreAuthClaimResult preAuthClaimResult,PredetCheck predetCheck) {
			preAuthClaimResult.Reason=predetCheck.Text;
			preAuthClaimResult.ReasonCode=predetCheck.Reason;
		}

		///<summary>Makes the preauthorization for the procedures and the patient's plan (PlanNum and InsSubNum) as the PreAuthorization button does,
		///without opening Edit Claim: the claim (status W), a preauth claimproc for each procedure with the plan's estimate, the codes' default claim
		///notes, then the estimates calculated. funcConfirm answers the button's one question (a $0 procedure when the practice warns); the program's own
		///predeterminations answer yes. Stops with a reason where the button stops. isTickedByProvider: nobody is at the button, the provider ticked the procedures.</summary>
		public static PreAuthClaimResult Create(Patient patient,Family family,List<long> listProcNums,long planNum,long insSubNum,Func<string,bool> funcConfirm,bool isTickedByProvider=false) {
			Meth.NoCheckMiddleTierRole();
			PreAuthClaimResult preAuthClaimResult=new PreAuthClaimResult();
			SetCheck(preAuthClaimResult,GetClearinghouseCheck(PrefC.GetLong(PrefName.ClearinghouseDefaultDent),PrefC.GetBool(PrefName.ShowFeatureMedicalInsurance),
				PrefC.GetLong(PrefName.ClearinghouseDefaultMed)));
			if(preAuthClaimResult.Reason!="") {
				return preAuthClaimResult;
			}
			List<PatPlan> listPatPlans=PatPlans.Refresh(patient.PatNum);
			List<InsSub> listInsSubs=InsSubs.RefreshForFam(family);
			List<InsPlan> listInsPlans=InsPlans.RefreshForSubList(listInsSubs);
			List<Benefit> listBenefits=Benefits.Refresh(listPatPlans,listInsSubs);
			List<ClaimProc> listClaimProcs=ClaimProcs.Refresh(patient.PatNum);
			PatPlan? patPlan=listPatPlans.Find(x => x.InsSubNum==insSubNum);
			InsSub? insSub=listInsSubs.Find(x => x.InsSubNum==insSubNum);
			InsPlan? insPlan=InsPlans.GetPlan(planNum,listInsPlans);
			if(patPlan==null || insSub==null || insPlan==null || insSub.PlanNum!=insPlan.PlanNum) {
				SetCheck(preAuthClaimResult,new PredetCheck(PredetReasons.NO_INSURANCE,Lans.g("PreAuthL","The insurance plan is no longer attached to the patient.")));
				return preAuthClaimResult;
			}
			List<Procedure> listProcedures=Procedures.GetManyProc(listProcNums,false)
				.FindAll(x => x.ProcStatus.In(ProcStat.TP,ProcStat.TPi) && x.ProcNumLab==0);//Labs are attached through their parent procedure.
			if(CultureInfo.CurrentCulture.Name.EndsWith("CA") && listProcedures.Count>CANADA_MAX_PROCS) {//Canada: seven procedures per preauthorization.
				preAuthClaimResult.ListProcNumsLeft=listProcedures.Skip(CANADA_MAX_PROCS).Select(x => x.ProcNum).ToList();
				listProcedures=listProcedures.Take(CANADA_MAX_PROCS).ToList();
			}
			ClaimZeroDollarProcBehavior claimZeroDollarProcBehavior=PIn.Enum<ClaimZeroDollarProcBehavior>(PrefC.GetInt(PrefName.ClaimZeroDollarProcBehavior));
			SetCheck(preAuthClaimResult,GetProcedureCheck(listProcedures,x => Procedures.NoBillIns(x,listClaimProcs,insPlan.PlanNum),PrefC.HasClinicsEnabled,
				PrefC.GetBool(PrefName.EasyHidePublicHealth),claimZeroDollarProcBehavior));
			if(preAuthClaimResult.Reason!="") {
				return preAuthClaimResult;
			}
			bool isClaimsAreaServed;
			try {
				isClaimsAreaServed=Api.ApiClaims.IsClaimsAreaServed();
			}
			catch(Api.ApiException ex) {//The API owns the claims area and does not answer: nothing is made.
				preAuthClaimResult.Reason=ex.Message;
				preAuthClaimResult.ReasonCode=PredetReasons.OTHER;
				return preAuthClaimResult;
			}
			if(isClaimsAreaServed) {
				return CreateRouted(preAuthClaimResult,patient,listProcedures,insPlan,insSub,patPlan,funcConfirm,isTickedByProvider);
			}
			if(claimZeroDollarProcBehavior==ClaimZeroDollarProcBehavior.Warn && listProcedures.Any(x => CompareDouble.IsZero(x.ProcFee))
				&& !funcConfirm(Lans.g("ContrTreat","You are about to make a claim that will include a $0 procedure.  Continue?")))
			{
				preAuthClaimResult.IsCancelled=true;
				return preAuthClaimResult;
			}
			Claim claim=new Claim();
			claim.PatNum=patient.PatNum;
			claim.ClaimNote="";
			claim.ClaimStatus="W";
			claim.DateSent=DateTime.Today;
			claim.DateSentOrig=DateTime.MinValue;
			claim.PlanNum=insPlan.PlanNum;
			claim.InsSubNum=insSub.InsSubNum;
			claim.ClaimForm=insPlan.ClaimFormNum;
			claim.MedType=EnumClaimMedType.Dental;
			if(insPlan.IsMedical) {
				claim.MedType=PrefC.GetBool(PrefName.ClaimMedTypeIsInstWhenInsPlanIsMedical) ? EnumClaimMedType.Institutional : EnumClaimMedType.Medical;
			}
			claim.ProvTreat=0;
			for(int i=0;i<listProcedures.Count;i++) {
				if(claim.ProvTreat==0) {//At least one provider is set.
					claim.ProvTreat=listProcedures[i].ProvNum;
				}
				if(!Providers.GetIsSec(listProcedures[i].ProvNum)) {
					claim.ProvTreat=listProcedures[i].ProvNum;
				}
				if(!claim.IsOrtho && PrefC.GetBool(PrefName.OrthoClaimMarkAsOrtho)) {
					CovCat covCatOrtho=CovCats.GetFirstOrDefault(x => x.EbenefitCat==EbenefitCategory.Orthodontics,true);
					string procCode=ProcedureCodes.GetStringProcCode(listProcedures[i].CodeNum,doThrowIfMissing:false);
					if(covCatOrtho!=null && CovSpans.IsCodeInSpans(procCode,CovSpans.GetWhere(x => x.CovCatNum==covCatOrtho.CovCatNum))) {
						claim.IsOrtho=true;
					}
				}
			}
			claim.ClinicNum=listProcedures[0].ClinicNum;
			if(Providers.GetIsSec(claim.ProvTreat)) {
				claim.ProvTreat=patient.PriProv;
			}
			claim.ProvBill=Providers.GetBillingProvNum(claim.ProvTreat,claim.ClinicNum);
			Provider provider=Providers.GetProv(claim.ProvTreat);
			if(provider!=null && provider.ProvNumBillingOverride!=0) {
				claim.ProvBill=provider.ProvNumBillingOverride;
			}
			claim.ClaimForm=ClaimFormDefaults.GetClaimFormNumForNewClaim(claim.ProvBill,claim.ProvTreat,insPlan.ClaimFormNum);//26.2: the providers' default claim form
			claim.EmployRelated=YN.No;
			claim.ClaimType="PreAuth";
			claim.AttachedFlags="Mail";
			claim.PatRelat=patPlan.Relationship;
			claim.PlaceService=listProcedures[0].PlaceService;
			claim=Claims.GetClaim(Claims.Insert(claim));
			claim.ClaimIdentifier=Claims.ConvertClaimId(claim,patient);//As Edit Claim's Save, which nobody may press; stored with the totals below.
			List<ClaimProc> listClaimProcsNew=new List<ClaimProc>();
			List<long> listCodeNumsNoted=new List<long>();//Codes whose default claim note is already on the claim.
			for(int i=0;i<listProcedures.Count;i++) {
				ClaimProc claimProcExisting=ClaimProcs.GetEstimate(listClaimProcs,listProcedures[i].ProcNum,insPlan.PlanNum,insSub.InsSubNum);
				double insPayEst=0;
				if(claimProcExisting!=null) {
					insPayEst=claimProcExisting.InsPayEst;
				}
				ProcedureCode procedureCode=ProcedureCodes.GetProcCode(listProcedures[i].CodeNum);
				ClaimProc claimProc=new ClaimProc();
				ClaimProcs.CreateEst(claimProc,listProcedures[i],insPlan,insSub,0,insPayEst,false,true);//Preauth estimate.
				claimProc.ClaimNum=claim.ClaimNum;
				claimProc.NoBillIns=(claimProcExisting!=null) ? claimProcExisting.NoBillIns : false;
				if(CultureInfo.CurrentCulture.Name.EndsWith("CA") && claimProcExisting!=null) {
					claimProc.Percentage=claimProcExisting.Percentage;
				}
				claimProc.FeeBilled=listProcedures[i].ProcFee;
				if(insPlan.UseAltCode && procedureCode.AlternateCode1!="") {
					claimProc.CodeSent=procedureCode.AlternateCode1;
				}
				else if(insPlan.IsMedical && listProcedures[i].MedicalCode!="") {
					claimProc.CodeSent=listProcedures[i].MedicalCode;
				}
				else {
					claimProc.CodeSent=ProcedureCodes.GetStringProcCode(listProcedures[i].CodeNum);
					if(claimProc.CodeSent.Length>5 && claimProc.CodeSent.Substring(0,1)=="D") {
						claimProc.CodeSent=claimProc.CodeSent.Substring(0,5);
					}
					if(CultureInfo.CurrentCulture.Name.EndsWith("CA") && claimProc.CodeSent.Length>5) {
						claimProc.CodeSent=claimProc.CodeSent.Substring(0,5);
					}
				}
				listClaimProcsNew.Add(claimProc);
				if(!listCodeNumsNoted.Contains(procedureCode.CodeNum)) {
					if(claim.ClaimNote.Length>0 && !string.IsNullOrEmpty(procedureCode.DefaultClaimNote)) {
						claim.ClaimNote+="\n";
					}
					claim.ClaimNote=TextFit.AtWord(claim.ClaimNote+procedureCode.DefaultClaimNote,ColumnWidths.Get<Claim>(nameof(Claim.ClaimNote)));
					listCodeNumsNoted.Add(procedureCode.CodeNum);
				}
			}
			for(int i=0;i<listClaimProcsNew.Count;i++) {
				listClaimProcsNew[i].LineNumber=(byte)(i+1);
				ClaimProcs.Insert(listClaimProcsNew[i]);
			}
			Claims.CalculateAndUpdate(Procedures.Refresh(patient.PatNum),listInsPlans,claim,listPatPlans,listBenefits,patient,listInsSubs);
			preAuthClaimResult.Claim=claim;
			return preAuthClaimResult;
		}

		///<summary>CLAIMS-MOVE-4 (docs/specs/claims-move-program.md, section 4.2): with the claims area served by the OpenPMS API, the preauthorization
		///is made by createClaimsFromProcedures (ClaimType PreAuth, the plan and subscriber, Source TreatPlan) after the program's own checks above; the
		///$0 question comes back from the API and goes to funcConfirm. The claim is read back as the program's code returns it.</summary>
		private static PreAuthClaimResult CreateRouted(PreAuthClaimResult preAuthClaimResult,Patient patient,List<Procedure> listProcedures,InsPlan insPlan,
			InsSub insSub,PatPlan patPlan,Func<string,bool> funcConfirm,bool isTickedByProvider)
		{
			Api.CreateClaimsFromProceduresRequest createClaimsFromProceduresRequest=Api.ApiClaims.MakeCreateRequest(patient.PatNum,
				listProcedures.Select(x => x.ProcNum),"PreAuth",insPlan.PlanNum,insSub.InsSubNum,patPlan.Relationship.ToString(),Api.ApiClaims.SourceTreatPlan);
			preAuthClaimResult.IsTickedToldToApi=isTickedByProvider && Api.ApiClaims.SetTickedByProvider(createClaimsFromProceduresRequest);
			ClaimsRoutedCreate claimsRoutedCreate=ClaimsAreaRouted.CreateClaims(createClaimsFromProceduresRequest,Api.ApiClaims.MakeConfirmAsker(funcConfirm));
			if(claimsRoutedCreate.IsCancelled) {
				preAuthClaimResult.IsCancelled=true;
				return preAuthClaimResult;
			}
			if(claimsRoutedCreate.ErrorText!="" || claimsRoutedCreate.ListClaims.Count==0) {
				preAuthClaimResult.Reason=claimsRoutedCreate.ErrorText!="" ? claimsRoutedCreate.ErrorText
					: Lans.g("PreAuthL","The OpenPMS API made no preauthorization.");
				preAuthClaimResult.ReasonCode=PredetReasons.OTHER;
				preAuthClaimResult.ListProcNumsLeft.Clear();
				preAuthClaimResult.IsAnotherAtIt=isTickedByProvider && IsAnotherAtIt(claimsRoutedCreate.Failure);
				return preAuthClaimResult;
			}
			preAuthClaimResult.Claim=claimsRoutedCreate.ListClaims[0];
			return preAuthClaimResult;
		}

		///<summary>PREDET-SERVER: why the API made no preauthorization means that another is at it (PreAuthClaimResult.IsAnotherAtIt).</summary>
		public static bool IsAnotherAtIt(Api.ApiException? apiException) {
			return apiException?.Status==409 && (apiException.IsRecordBusy || apiException.Code==Api.ApiClaims.CodeClaimsOwnedByProgram);
		}

		///<summary>The claim identifier that Edit Claim's Save puts on a claim without one, for a preauthorization that is sent without that window: no 837 goes without it. One that the claim has
		///stays, and so does one that this user may not see. When it cannot be stored, that is logged, and the check before the send says what is missing.</summary>
		public static void FillClaimIdentifier(Claim claim,Patient? patient=null) {
			if(Api.Rows.ApiLeftOut.IsNotKnown(claim,nameof(Claim.ClaimIdentifier)) || !string.IsNullOrWhiteSpace(claim.ClaimIdentifier)) {
				return;
			}
			string claimIdentifier=Claims.ConvertClaimId(claim,patient);
			try {
				if(Api.ApiClaims.IsClaimsAreaServed()) {
					//An empty one is filled in by the save. The save needs a column of the claim: its type stays what it is.
					Api.ApiClaims.SaveClaimEdit(claim.ClaimNum,new JsonObject { ["Claim"]=new JsonObject { ["ClaimType"]=claim.ClaimType },["ClaimIdentifier"]=claimIdentifier },x => null);
				}
				else {
					Claims.UpdateClaimIdentifier(claim.ClaimNum,claimIdentifier);
				}
				claim.ClaimIdentifier=claimIdentifier;
			}
			catch(Api.ApiException ex) {
				Api.ApiLog.Write("PREDET: preauthorization "+claim.ClaimNum.ToString(CultureInfo.InvariantCulture)+" has no claim identifier, and none could be stored: "+ex.ToLogLine());
			}
		}
	}
}
