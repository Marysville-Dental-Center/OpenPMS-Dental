// READS-G10: the windows of one ERA (docs/port-notes/READS-DEPOSITS.md, part 2): what the payer's message says as the server reads it against what the program reads, the claim that each of its claims is
// matched with and how far it is entered, the claims to match one with, Find Claim Match, the ERAs of a claim, the message itself, and the report of what was posted automatically with its sums.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ClaimsArea;
using OpenPmsDentalBusiness.Api.SetupLists;
using DbClaim=OpenPmsDentalBusiness.Claim;
using DbClaimProc=OpenPmsDentalBusiness.ClaimProc;
using DbPatient=OpenPmsDentalBusiness.Patient;
using DbPatPlan=OpenPmsDentalBusiness.PatPlan;
using EraNotRead=OpenPmsDentalBusiness.EraNotRead;
using Etrans=OpenPmsDentalBusiness.Etrans;
using Etrans835=OpenPmsDentalBusiness.Etrans835;
using Etrans835Attach=OpenPmsDentalBusiness.Etrans835Attach;

namespace ApiTrialTests.Reads {
	public static class EraWindowReads {
		public const string ERA="ERA, as its window shows it";
		public const string MATCH="ERA, Find Claim Match";
		public const string CHOICES="ERA, the claims to match one with";
		public const string OF_CLAIMS="The ERAs of a claim";
		public const string MESSAGE="ERA, its message";
		public const string REPORT="ERAs that were posted automatically";
		private const string TABLE=ReadResult.NAME+".";
		private static readonly EnumPermType[] _arrayRightsEra=new[] { EnumPermType.ClaimView,EnumPermType.InsPayCreate,EnumPermType.ClaimSend,EnumPermType.Reports };

		public static IEnumerable<ReadTrial> Get() {
			yield return new ReadTrial(ERA) { Operations=new[] { ApiOperations.GetEraEdit },Rights=_arrayRightsEra,Cases=GetEraCases };
			yield return new ReadTrial(MATCH) { Operations=new[] { ApiOperations.GetEraEdit },Rights=_arrayRightsEra,Cases=GetMatchCases };
			yield return new ReadTrial(CHOICES) { Operations=new[] { ApiOperations.GetEraClaimChoices },Rights=new[] { EnumPermType.InsPayCreate },Cases=GetChoiceCases };
			yield return new ReadTrial(OF_CLAIMS) { Operations=new[] { ApiOperations.GetErasOfClaims },Rights=new[] { EnumPermType.ClaimView },Cases=GetCasesOfClaims };
			yield return new ReadTrial(MESSAGE) { Operations=new[] { ApiOperations.GetEtransMessageText },Rights=new[] { EnumPermType.ClaimView },
				Cases=x => GetEtranss(x).Where(y => y.EtransMessageTextNum>0).GroupBy(y => y.EtransMessageTextNum).Select(y => y.First()).Select(y => new ReadCase("EtransNum "+y.EtransNum,
					() => MessageTextShown.GetShown(EtransMessageTexts.GetMessageText(y.EtransMessageTextNum),y),
					//The API masks the values of the persons itself
					() => MessageTextShown.GetShown(EraReads.ReadMessageText(y.EtransMessageTextNum),null))) };
			yield return new ReadTrial(REPORT) { Operations=new[] { ApiOperations.GetEraAutoProcessedReport },Rights=new[] { EnumPermType.Reports },Cases=GetReportCases };
		}

		#region Which ERAs
		private static List<Etrans> GetEtranss(ReadData readData) {
			List<long> listEtransNums=readData.GetNums("SELECT etrans.EtransNum FROM etrans INNER JOIN etransmessagetext ON etransmessagetext.EtransMessageTextNum=etrans.EtransMessageTextNum "
				+"WHERE etrans.Etype="+POut.Int((int)EtransType.ERA_835)+" AND etransmessagetext.MessageText LIKE 'ISA%' ORDER BY etrans.EtransNum DESC LIMIT 20");
			return Etranss.GetMany(listEtransNums.ToArray()).OrderBy(x => x.EtransNum).ToList();
		}

		private static List<string> GetTransactionSets(Etrans etrans) {
			return new X12object(EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum)).GetTranSetIds();
		}

		///<summary>Each payment, as somebody has it open: an old message with several is asked for with the one that was chosen.</summary>
		private static IEnumerable<(string name,Etrans etrans,string transactionSet)> GetPayments(ReadData readData) {
			foreach(Etrans etrans in GetEtranss(readData)) {
				List<string> listTransactionSets=GetTransactionSets(etrans);
				if(listTransactionSets.Count<2 || etrans.TranSetId835!="") {
					yield return ("EtransNum "+etrans.EtransNum,etrans,"");
					continue;
				}
				foreach(string transactionSet in listTransactionSets) {
					yield return ("EtransNum "+etrans.EtransNum+", payment "+transactionSet,etrans,transactionSet);
				}
			}
		}

		private static X835 ReadDirect(Etrans etrans,string transactionSet) {
			return new X835(etrans,EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum),transactionSet=="" ? etrans.TranSetId835 : transactionSet,Etrans835Attaches.GetForEtrans(etrans.EtransNum));
		}

		private static EraRead ReadRouted(EraQuestion eraQuestion) {
			return EraReads.Read(eraQuestion)??throw EraReads.MakeGone();
		}
		#endregion Which ERAs

		#region One ERA
		private static IEnumerable<ReadCase> GetEraCases(ReadData readData) {
			foreach(Etrans etrans in GetEtranss(readData).Where(x => x.TranSetId835=="")) {
				if(GetTransactionSets(etrans).Count>1) {
					yield return new ReadCase("EtransNum "+etrans.EtransNum+", which payment",() => string.Join(",",GetTransactionSets(etrans)),
						() => string.Join(",",ReadRouted(new EraQuestion(etrans.EtransNum)).ListChoices.Select(x => x.TransactionSet)));
				}
			}
			foreach((string name,Etrans etrans,string transactionSet) in GetPayments(readData)) {
				foreach(bool hasSums in new[] { false,true }) {
					yield return new ReadCase(name+(hasSums ? ", with the sums of the report" : ""),() => ShowEraDirect(ReadDirect(etrans,transactionSet),hasSums),
						() => ShowEraRouted(ReadRouted(new EraQuestion(etrans.EtransNum,transactionSet,hasSums:hasSums)),hasSums)) {
							Rules=new ReadRules { Keys={ [TABLE+"ERA"]="What",[TABLE+"Claims"]="ClpSegmentIndex",[TABLE+"States"]="ClpSegmentIndex",[TABLE+"Lines"]="SvcSegmentIndex" } } };
				}
			}
		}

		private static DataSet ShowEraDirect(X835 x835,bool hasSums) {
			x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listEtrans835Attaches,out List<Hx835_ShortClaimProc> listHx835_ShortClaimProcs);
			List<Hx835_ShortClaimProc> listHx835_ShortClaimProcsUnsent=!hasSums ? new List<Hx835_ShortClaimProc>()
				: Hx835_ShortClaimProc.GetUnsentForProcNums(listHx835_ShortClaimProcs.Select(x => x.ProcNum).Where(x => x!=0).ToList());
			//As EtransL.TryDeleteEra
			X835Status x835Status=x835.GetStatusForDelete(x835.GetClaimDataList(x835.RefreshClaims().Select(x => new Hx835_ShortClaim(x)).ToList()),listHx835_ShortClaimProcs,listEtrans835Attaches);
			DataSet dataSet=ShowMessage(x835,x835.EtransSource,x835Status==X835Status.FinalizedAllDetached || x835Status==X835Status.Unprocessed);
			DataTable table=MakeStates(dataSet);
			foreach(Hx835_Claim hx835_Claim in x835.ListClaimsPaid) {
				DbClaim? claim=hx835_Claim.GetClaimFromDb();
				DbPatient? patient=claim==null ? null : Patients.GetPat(claim.PatNum);
				List<Hx835_ShortClaimProc> listOfClaim=claim==null ? new List<Hx835_ShortClaimProc>() : listHx835_ShortClaimProcs.FindAll(x => x.ClaimNum==claim.ClaimNum);
				EraMissing eraMissing=claim==null ? new EraMissing() : EraAmountMissing.Get(hx835_Claim,listHx835_ShortClaimProcs,listEtrans835Attaches);
				AddState(table,hx835_Claim,claim,patient,claim!=null && patient!=null && !hx835_Claim.DoesPatientNameMatch(patient),listHx835_ShortClaimProcs,listEtrans835Attaches,eraMissing,
					!hasSums || claim==null ? null : MakeSums(listOfClaim),listOfClaim.Count>0 && listHx835_ShortClaimProcsUnsent.Exists(x => x.ClaimNum!=claim!.ClaimNum && listOfClaim.Exists(y => y.ProcNum==x.ProcNum)));
			}
			return dataSet;
		}

		private static DataSet ShowEraRouted(EraRead eraRead,bool hasSums) {
			X835 x835=eraRead.X835??throw new InvalidOperationException("ERA "+eraRead.Etrans.EtransNum+" came without its payment.");
			DataSet dataSet=ShowMessage(x835,eraRead.Etrans,eraRead.DeleteRefusal==null);
			DataTable table=MakeStates(dataSet);
			foreach(Hx835_Claim hx835_Claim in x835.ListClaimsPaid) {
				EraClaimState eraClaimState=hx835_Claim.StateOfApi;
				AddState(table,hx835_Claim,eraClaimState.Claim,eraClaimState.Patient,eraClaimState.DoNamesDiffer,new List<Hx835_ShortClaimProc>(),new List<Etrans835Attach>(),eraClaimState.Missing,
					hasSums ? eraClaimState.Sums : null,eraClaimState.HasUnsentClaims);
			}
			return dataSet;
		}

		///<summary>As the report's window: what was overridden counts in place of the estimated write-off.</summary>
		private static EraDataSums MakeSums(List<Hx835_ShortClaimProc> listHx835_ShortClaimProcs) {
			return new EraDataSums { InsPayEst=listHx835_ShortClaimProcs.Sum(x => x.InsPayEst),InsPayAmt=listHx835_ShortClaimProcs.Sum(x => x.InsPayAmt),WriteOff=listHx835_ShortClaimProcs.Sum(x => x.WriteOff),
				WriteOffEst=listHx835_ShortClaimProcs.Sum(x => !CompareDouble.IsEqual(x.WriteOffEstOverride,-1) ? x.WriteOffEstOverride : CompareDouble.IsEqual(x.WriteOffEst,-1) ? 0 : x.WriteOffEst) };
		}

		private static DataTable AddTable(DataSet dataSet,string name,params string[] arrayColumns) {
			DataTable table=dataSet.Tables.Add(name);
			arrayColumns.ToList().ForEach(x => table.Columns.Add(x));
			return table;
		}

		private static void AddRow(DataTable table,params object?[] arrayValues) {
			table.Rows.Add(arrayValues.Select(x => (object)(ReadResult.ToText(x)??"")).ToArray());
		}

		private static DataTable MakeStates(DataSet dataSet) {
			return AddTable(dataSet,"States","ClpSegmentIndex","Match","ClaimNum","PatNum","Patient","NamesDiffer","ClinicNum","ClaimType","ClaimStatus","DateService","ClaimFee","PlanNum","IsEntered","MayBeEntered",
				"IsEnteredFromIt","IsSupplemental","Missing","IsMissingNotRead","Sums","HasUnsentClaims");
		}

		///<summary>claim: null when none is matched, and also when it is gone: then another one can be picked.</summary>
		private static void AddState(DataTable table,Hx835_Claim hx835_Claim,DbClaim? claim,DbPatient? patient,bool doNamesDiffer,List<Hx835_ShortClaimProc> listHx835_ShortClaimProcs,
			List<Etrans835Attach> listEtrans835Attaches,EraMissing eraMissing,EraDataSums? eraDataSums,bool hasUnsentClaims)
		{
			EraClaimStatus eraClaimStatus=claim==null && hx835_Claim.ClaimNum!=0 ? EraClaimStatus.NotMatched : hx835_Claim.ClaimStatus;
			AddRow(table,hx835_Claim.ClpSegmentIndex,eraClaimStatus+(eraClaimStatus==EraClaimStatus.Attached ? hx835_Claim.IsAttachedToClaim ? ", stored" : ", found" : ""),claim?.ClaimNum??0,claim?.PatNum??0,
				claim==null ? "" : patient?.GetNameLF()??"",doNamesDiffer,claim?.ClinicNum??0,claim?.ClaimType,claim?.ClaimStatus,claim?.DateService.ToString("yyyy-MM-dd"),claim==null ? "" : claim.ClaimFee.ToString("F2"),claim?.PlanNum??0,
				claim!=null && hx835_Claim.IsProcessed(listHx835_ShortClaimProcs,listEtrans835Attaches),claim!=null && hx835_Claim.MayBeProcessed(listHx835_ShortClaimProcs,listEtrans835Attaches),
				claim!=null && EraClaimProcLinks.IsEnteredFromEraClaim(hx835_Claim,listHx835_ShortClaimProcs,listEtrans835Attaches),
				claim!=null && hx835_Claim.GetIsSupplemental(listEtrans835Attaches,listHx835_ShortClaimProcs),eraMissing.Amount.ToString("F2"),eraMissing.IsNotRead,
				eraDataSums==null ? "" : eraDataSums.InsPayEst.ToString("F2")+", "+eraDataSums.InsPayAmt.ToString("F2")+", "+eraDataSums.WriteOffEst.ToString("F2")+", "+eraDataSums.WriteOff.ToString("F2"),hasUnsentClaims);
		}

		///<summary>What the payer's message says, in the words of the windows. Numbers of persons are shown as the user may see them.</summary>
		private static DataSet ShowMessage(X835 x835,Etrans etrans,bool canBeDeleted) {
			DataSet dataSet=new DataSet();
			DataTable table=AddTable(dataSet,"ERA","What","Value");
			AddRow(table,"Note",etrans.Note);
			AddRow(table,"Date",etrans.DateTimeTrans);
			AddRow(table,"Can be deleted",canBeDeleted);
			AddRow(table,"Payer",string.Join(" | ",x835.PayerName,x835.PayerId,x835.PayerAddress,x835.PayerCity,x835.PayerState,x835.PayerZip));
			AddRow(table,"Contact",x835.GetPayerContactInfo());
			AddRow(table,"Payee",string.Join(" | ",x835.PayeeName,x835.PayeeIdType,x835.PayeeId));
			AddRow(table,"Handling",x835.TransactionHandlingDescript);
			AddRow(table,"Method",x835.PaymentMethodCode+" "+x835.PayMethodDescript);
			AddRow(table,"Amount",EraShown.Payment(x835));
			AddRow(table,"Is a credit",x835.IsCredit);
			AddRow(table,"Account",x835.AccountNumReceiving);
			AddRow(table,"Effective",EraShown.Date(x835.DateEffective));
			AddRow(table,"Number of the check or transfer",x835.TransRefNum);
			AddRow(table,"Control number",x835.ControlId);
			AddRow(table,"Sum of the claims",EraShown.InsPaidSum(x835));
			AddRow(table,"Sum of the provider adjustments",EraShown.ProvAdjustmentSum(x835));
			AddRow(table,"Worked out",EraShown.PaymentCalc(x835));
			AddRow(table,"Not read",EraNotRead.GetTextEra(x835));
			table=AddTable(dataSet,"ProviderAdjustments","Npi","FiscalPeriod","Reason","Reference","Amount");
			foreach(Hx835_ProvAdj hx835_ProvAdj in x835.ListProvAdjustments) {
				AddRow(table,hx835_ProvAdj.Npi,hx835_ProvAdj.GetFiscalPeriodShown(),hx835_ProvAdj.ReasonCode+" "+hx835_ProvAdj.ReasonCodeDescript,hx835_ProvAdj.RefIdentification,hx835_ProvAdj.GetAmountShown());
			}
			EnumEraAmount[] arrayAmounts=Enum.GetValues<EnumEraAmount>();
			table=AddTable(dataSet,"Claims",new[] { "ClpSegmentIndex","Npi","ControlNumber","PayerControlNumber","Status","IsPreauth","IsReversal","Patient","Subscriber","DatesService","DateReceived","Worked out","Sum of the adjustments",
				"Remarks","Not read","Split with" }.Concat(arrayAmounts.Select(x => x.ToString())).ToArray());
			foreach(Hx835_Claim hx835_Claim in x835.ListClaimsPaid) {
				AddRow(table,new object?[] { hx835_Claim.ClpSegmentIndex,hx835_Claim.Npi,hx835_Claim.ClaimTrackingNumber,hx835_Claim.PayerControlNumber,hx835_Claim.CodeClp02+" "+hx835_Claim.StatusCodeDescript,
					hx835_Claim.IsPreauth,hx835_Claim.IsReversal,hx835_Claim.PatientName.GetShown(),hx835_Claim.SubscriberName.GetShown(),EraShown.DatesService(hx835_Claim),EraShown.Date(hx835_Claim.DatePayerReceived),
					EraShown.InsPaidCalc(hx835_Claim),EraShown.Sum(hx835_Claim.ListClaimAdjustments),hx835_Claim.GetRemarks(),EraNotRead.GetTextClaims(new List<Hx835_Claim> { hx835_Claim }),
					string.Join(",",hx835_Claim.GetOtherNotDetachedSplitClaims().Select(x => x.ClpSegmentIndex)) }.Concat(arrayAmounts.Select(x => (object?)EraShown.Amount(hx835_Claim,x))).ToArray());
			}
			table=AddTable(dataSet,"Lines",new[] { "SvcSegmentIndex","Code","CodeBilled","DatesService","Worked out","Remarks","ProcNum","Ordinal","PlanNum" }.Concat(arrayAmounts.Select(x => x.ToString())).ToArray());
			foreach(Hx835_Proc hx835_Proc in x835.ListClaimsPaid.SelectMany(x => x.ListProcs)) {
				AddRow(table,new object?[] { hx835_Proc.SvcSegmentIndex,hx835_Proc.ProcCodeAdjudicated,hx835_Proc.ProcCodeBilled,EraShown.DatesService(hx835_Proc),EraShown.InsPaidCalc(hx835_Proc),hx835_Proc.GetRemarks(),
					hx835_Proc.ProcNum,hx835_Proc.PlanOrdinal,hx835_Proc.PlanNum }.Concat(arrayAmounts.Select(x => (object?)EraShown.Amount(hx835_Proc,x))).ToArray());
			}
			table=AddTable(dataSet,"Adjustments","SegmentIndex","Group","Reason","IsDeductible","Amount");
			DataTable tableInfos=AddTable(dataSet,"Facts","SegmentIndex","Name","Value","IsRemark");
			foreach(Hx835_Claim hx835_Claim in x835.ListClaimsPaid) {
				AddDetails(table,tableInfos,hx835_Claim.ClpSegmentIndex,hx835_Claim.ListClaimAdjustments,hx835_Claim.ListAdjudicationInfo.Concat(hx835_Claim.ListSupplementalInfo));
				hx835_Claim.ListProcs.ForEach(x => AddDetails(table,tableInfos,x.SvcSegmentIndex,x.ListProcAdjustments,x.ListSupplementalInfo));
			}
			return dataSet;
		}

		private static void AddDetails(DataTable tableAdjustments,DataTable tableInfos,int segmentIndex,List<Hx835_Adj> listHx835_Adjs,IEnumerable<Hx835_Info> infos) {
			listHx835_Adjs.ForEach(x => AddRow(tableAdjustments,segmentIndex,x.AdjCode+" "+x.AdjustRemarks,x.ReasonCode+" "+x.ReasonDescript,x.IsDeductible,x.GetAmountShown()));
			infos.ToList().ForEach(x => AddRow(tableInfos,segmentIndex,x.FieldName,x.GetValueShown(),x.IsRemarkCode));
		}
		#endregion One ERA

		#region What a claim of it can be matched with
		///<summary>For each claim that somebody detached, all of them at once, as when they are marked together.</summary>
		private static IEnumerable<ReadCase> GetMatchCases(ReadData readData) {
			foreach((string name,Etrans etrans,string transactionSet) in GetPayments(readData)) {
				List<int> listDetached=ReadDirect(etrans,transactionSet).ListClaimsPaid.FindAll(x => x.ClaimStatus==EraClaimStatus.ManuallyDetached).ConvertAll(x => x.ClpSegmentIndex);
				if(listDetached.Count==0) {
					continue;
				}
				string ToText(IEnumerable<(int clpSegmentIndex,long claimNum)> matches) => string.Join("; ",matches.Select(x => x.clpSegmentIndex+": "+x.claimNum));
				yield return new ReadCase(name,() => {
					X835 x835=ReadDirect(etrans,transactionSet);
					List<Hx835_Claim> listHx835_Claims=x835.ListClaimsPaid.FindAll(x => listDetached.Contains(x.ClpSegmentIndex));
					List<long>? listClaimNums=Claims.GetClaimFromX12(x835.GetClaimMatches(listHx835_Claims));
					return ToText(listHx835_Claims.Select((x,index) => (x.ClpSegmentIndex,listClaimNums?[index]??0)));
				},() => ToText(ReadRouted(new EraQuestion(etrans.EtransNum,transactionSet,listFindFor:listDetached)).X835!.ListClaimsPaid.Where(x => listDetached.Contains(x.ClpSegmentIndex))
					.Select(x => (x.ClpSegmentIndex,x.ClaimNum))));
			}
		}

		///<summary>For the patient that the program finds by the name, and for one that somebody chose: the matched claim's.</summary>
		private static IEnumerable<ReadCase> GetChoiceCases(ReadData readData) {
			foreach((string name,Etrans etrans,string transactionSet) in GetPayments(readData)) {
				foreach(Hx835_Claim hx835_Claim in ReadDirect(etrans,transactionSet).ListClaimsPaid) {
					int clpSegmentIndex=hx835_Claim.ClpSegmentIndex;
					string lName=hx835_Claim.PatientName.Lname??"";
					string fName=hx835_Claim.PatientName.Fname??"";
					foreach(long patNum in new[] { 0,hx835_Claim.GetClaimFromDb()?.PatNum??0 }.Distinct()) {
						yield return new ReadCase(name+", claim "+clpSegmentIndex+(patNum==0 ? "" : ", PatNum "+patNum),() => ShowChoicesDirect(patNum==0 ? FindPatient(lName,fName) : patNum),() => {
							EraClaimChoicesRead eraClaimChoicesRead=EraReads.ReadChoices(new EraQuestion(etrans.EtransNum,transactionSet),clpSegmentIndex,patNum);
							return ShowChoices(eraClaimChoicesRead.Patient,eraClaimChoicesRead.ListClaims,x => eraClaimChoicesRead.GetCarrierName(x.ClaimNum),x => eraClaimChoicesRead.GetOrdinal(x.ClaimNum),
								x => eraClaimChoicesRead.GetClaimProcs(x.ClaimNum));
						}) { Rules=new ReadRules { Keys={ [TABLE+"Claims"]="ClaimNum",[TABLE+"Procedures"]="ClaimProcNum" },
							TablesWithoutOrder=new[] { TABLE+"Claims",TABLE+"Procedures" } } };//the window sorts the claims, and shows the procedures of one by what they match
					}
				}
			}
		}

		///<summary>As FormEtrans835Edit.ClaimSelectionHelper: the one with that name, 0 when nobody or more than one has it.</summary>
		private static long FindPatient(string lName,string fName) {
			PtTableSearchParams ptTableSearchParams=new PtTableSearchParams(doLimit:false,lName,fName,"","",hideInactive:false,"","","","","",0,guarOnly:false,showArchived:false,DateTime.MinValue,0,"","","","","","","");
			ptTableSearchParams.RowsMax=2;
			DataTable table=Patients.GetPtDataTable(ptTableSearchParams);
			return table.Rows.Count==1 ? PIn.Long(table.Rows[0]["PatNum"].ToString()) : 0;
		}

		private static DataSet ShowChoicesDirect(long patNum) {
			List<DbPatPlan> listPatPlans=PatPlans.GetPatPlansForPat(patNum);
			return ShowChoices(patNum==0 ? null : Patients.GetLim(patNum),patNum==0 ? new List<DbClaim>() : Claims.Refresh(patNum),x => Carriers.GetName(InsPlans.RefreshOne(x.PlanNum)?.CarrierNum??0),
				x => PatPlans.GetOrdinal(x.InsSubNum,listPatPlans),x => ClaimProcs.RefreshForClaim(x.ClaimNum));
		}

		private static DataSet ShowChoices(DbPatient? patient,IReadOnlyList<DbClaim> listClaims,Func<DbClaim,string> funcGetCarrierName,Func<DbClaim,int> funcGetOrdinal,Func<DbClaim,List<DbClaimProc>> funcGetClaimProcs) {
			DataSet dataSet=new DataSet();
			AddRow(AddTable(dataSet,"Patient","PatNum","Name"),patient?.PatNum??0,patient?.GetNameLF());
			DataTable table=AddTable(dataSet,"Claims","ClaimNum","DateService","Carrier","ClaimStatus","ClinicNum","ClaimFee","PlanNum","Ordinal");
			DataTable tableProcedures=AddTable(dataSet,"Procedures","ClaimProcNum","ClaimNum","ProcNum","CodeSent","FeeBilled","Status");
			foreach(DbClaim claim in listClaims) {
				AddRow(table,claim.ClaimNum,claim.DateService.ToString("yyyy-MM-dd"),funcGetCarrierName(claim),Claims.GetClaimStatusEnumFromCurClaim(claim),claim.ClinicNum,claim.ClaimFee.ToString("F2"),claim.PlanNum,funcGetOrdinal(claim));
				//Which of them the window goes by: FormEtrans835ClaimSelect.FillClaimDetails
				foreach(DbClaimProc claimProc in funcGetClaimProcs(claim).Where(x => x.ProcNum!=0 && x.Status.In(ClaimProcStatus.Received,ClaimProcStatus.NotReceived,ClaimProcStatus.Preauth))) {
					AddRow(tableProcedures,claimProc.ClaimProcNum,claimProc.ClaimNum,claimProc.ProcNum,claimProc.CodeSent,claimProc.FeeBilled.ToString("F2"),claimProc.Status);
				}
			}
			return dataSet;
		}
		#endregion What a claim of it can be matched with

		#region The ERAs of a claim
		private static IEnumerable<ReadCase> GetCasesOfClaims(ReadData readData) {
			List<long> listClaimNums=readData.GetNums("(SELECT DISTINCT ClaimNum FROM etrans835attach WHERE ClaimNum IN (SELECT ClaimNum FROM claim) ORDER BY ClaimNum DESC LIMIT 5) UNION "
				+"(SELECT ClaimNum FROM claim WHERE ClaimIdentifier!='' ORDER BY ClaimNum DESC LIMIT 8) UNION (SELECT ClaimNum FROM claim WHERE ClaimIdentifier!='' ORDER BY ClaimNum LIMIT 1)");
			foreach(long claimNum in listClaimNums) {
				yield return new ReadCase("ClaimNum "+claimNum,() => ShowErasDirect(new List<long> { claimNum }),() => ShowErasRouted(new List<long> { claimNum })) { Rules=MakeRulesOfClaims() };
			}
			yield return new ReadCase("all of these claims",() => ShowErasDirect(listClaimNums),() => ShowErasRouted(listClaimNums)) { Rules=MakeRulesOfClaims() };
		}

		///<summary>The program's own question asks for no order.</summary>
		private static ReadRules MakeRulesOfClaims() {
			return new ReadRules { Keys={ [ReadResult.NAME]="ClaimNum,EtransNum" },TablesWithoutOrder=new[] { ReadResult.NAME } };
		}

		///<summary>As EtransL.ViewEra: those that a claim is matched with, else those that name it.</summary>
		private static DataTable ShowErasDirect(List<long> listClaimNums) {
			DataTable table=MakeTableOfClaims();
			foreach(DbClaim claim in listClaimNums.Select(x => Claims.GetClaim(x))) {
				List<Etrans835Attach> listEtrans835Attaches=Etrans835Attaches.GetForClaimNums(claim.ClaimNum);
				List<Etrans> listEtranss=listEtrans835Attaches.Count==0 ? Etranss.GetErasOneClaim(claim.ClaimIdentifier,claim.DateService) : Etranss.GetMany(listEtrans835Attaches.Select(x => x.EtransNum).Distinct().ToArray());
				listEtranss.ForEach(x => AddRow(table,claim.ClaimNum,x.EtransNum,listEtrans835Attaches.Count>0,x.CarrierNameRaw,x.DateTimeTrans.ToString("yyyy-MM-dd HH:mm:ss"),x.Note));
			}
			return table;
		}

		private static DataTable ShowErasRouted(List<long> listClaimNums) {
			DataTable table=MakeTableOfClaims();
			//One payment of a message can have the claim twice: the window lists it once
			foreach(ErasOfClaimsItemsItem item in EraReads.ReadErasOfClaims(listClaimNums).GroupBy(x => (x.ClaimNum,x.EtransNum)).Select(x => x.First())) {
				AddRow(table,item.ClaimNum,item.EtransNum,item.IsMatched,item.PayerName,PracticeClock.FromApi(item.DateTimeTrans).ToString("yyyy-MM-dd HH:mm:ss"),item.Note);
			}
			return table;
		}

		private static DataTable MakeTableOfClaims() {
			DataTable table=new DataTable();
			new[] { "ClaimNum","EtransNum","IsMatched","PayerName","Date","Note" }.ToList().ForEach(x => table.Columns.Add(x));
			return table;
		}
		#endregion The ERAs of a claim

		#region The report
		private static IEnumerable<ReadCase> GetReportCases(ReadData readData) {
			List<X835AutoProcessed> listX835AutoProcesseds=Enum.GetValues<X835AutoProcessed>().Where(x => x!=X835AutoProcessed.None).ToList();
			(string name,EraListFilter filter)[] arrayFilters={
				("a year, all",new EraListFilter { HasAcknowledged=true,ListAutoProcessed=listX835AutoProcesseds }),
				("a year, not acknowledged",new EraListFilter { ListAutoProcessed=listX835AutoProcesseds }),
				("a year, incomplete, without preauthorizations and 0.00",new EraListFilter { HasAcknowledged=true,HasPreauths=false,HasZeroPayments=false,
					ListAutoProcessed={ X835AutoProcessed.SemiAutoIncomplete,X835AutoProcessed.FullAutoIncomplete } }) };
			foreach(long clinicNum in readData.GetClinicNums().Prepend(-1).Distinct()) {//-1: all
				foreach((string name,EraListFilter filter) in arrayFilters) {
					filter.DateFrom=DateTime.Today.AddYears(-1);
					filter.DateTo=DateTime.Today;
					List<long>? listClinicNums=clinicNum==-1 ? null : new List<long> { clinicNum };
					yield return new ReadCase(name+(clinicNum==-1 ? "" : ", ClinicNum "+clinicNum),() => ShowReport(ReadReportDirect(filter,listClinicNums)),() => {
						filter.ListClinicNums=listClinicNums;
						return ShowReport(ReadReportRouted(EraListQuestion.Of(filter,isReport:true)));
					}) { Rules=new ReadRules { Keys={ [ReadResult.NAME]="EtransNum" },TablesWithoutOrder=new[] { ReadResult.NAME } } };//the program's own has none
				}
			}
		}

		private static EraData ReadReportDirect(EraListFilter filter,List<long>? listClinicNums) {
			EraData eraData=EtransL.GetEraDataFiltered(true,new List<X835Status>(),listClinicNums??new List<long>(),"","",filter.DateFrom,filter.DateTo,"","","",false,listClinicNums==null,filter.ListAutoProcessed,
				filter.HasAcknowledged,filter.HasPreauths,filter.HasZeroPayments);
			List<Hx835_ShortClaimProc> listHx835_ShortClaimProcs=Hx835_ShortClaimProc.RefreshForClaims(eraData.ListAttached.Select(x => x.ClaimNum).ToList());
			eraData.ListSums=eraData.ListEtrans835s.ConvertAll(x => MakeSums(listHx835_ShortClaimProcs.FindAll(y => eraData.ListAttached.Exists(z => z.EtransNum==x.EtransNum && z.ClaimNum==y.ClaimNum))));
			return eraData;
		}

		private static EraData ReadReportRouted(EraListQuestion eraListQuestion) {
			EraListRows Send(EraListQuestion question) => new EraListRows(question,SetupListCalls.Send<JsonObject>(question.MakeCall()).Value!);
			EraListRows eraListRows=Send(eraListQuestion);
			while(eraListRows.IsOlderLeft) {
				EraListQuestion questionOlder=eraListRows.MakeQuestionForOlder();
				eraListRows.AddOlder(questionOlder,SetupListCalls.Send<JsonObject>(questionOlder.MakeCall()).Value!);
			}
			return eraListRows.Data;
		}

		private static DataTable ShowReport(EraData eraData) {
			DataTable table=new DataTable();
			new[] { "EtransNum","Date","PatientName","PayerName","Status","InsPaid","ClinicNums","Sums" }.ToList().ForEach(x => table.Columns.Add(x));
			for(int i=0;i<eraData.ListEtrans.Count;i++) {
				Etrans835 etrans835=eraData.ListEtrans835s[i];
				EraDataSums eraDataSums=eraData.ListSums[i];
				AddRow(table,etrans835.EtransNum,eraData.ListEtrans[i].DateTimeTrans.ToString("yyyy-MM-dd"),Hx835_Name.GetTextShown(etrans835.PatientName),etrans835.PayerName,etrans835.Status,
					eraData.HashSetInsPaidNotRead.Contains(etrans835.EtransNum) ? "" : etrans835.InsPaid.ToString("F2"),
					string.Join(",",eraData.ListAttached.Where(x => x.EtransNum==etrans835.EtransNum).Select(x => x.ClinicNum).Distinct().OrderBy(x => x)),
					eraDataSums.InsPayEst.ToString("F2")+", "+eraDataSums.InsPayAmt.ToString("F2")+", "+eraDataSums.WriteOffEst.ToString("F2")+", "+eraDataSums.WriteOff.ToString("F2"));
			}
			return table;
		}
		#endregion The report
	}
}
