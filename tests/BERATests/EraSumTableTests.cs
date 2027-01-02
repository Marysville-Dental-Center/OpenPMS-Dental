// What stands on a claim, and whether an ERA counts as entered by it (docs/specs/era-typed-before.md): the cases of tests\Shared\era-sum-table.json, which the OpenPMS API goes by as well, through the program's own rule. Every
// case that differs is named. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using UnitTestsCore;

namespace BERATests {
	[TestClass]
	public class EraSumTableTests {
		private static readonly DateTime _dateService=new DateTime(2026,9,1);
		private static int _countCases;

		///<summary>Where the program says something else on purpose: the case, and what it says. Each has its reason in the design.</summary>
		private static readonly Dictionary<int,string> _dictKnown=new Dictionary<int,string>();

		[TestInitialize]
		public void Init() {
			EraDb.Begin();
			Prefs.UpdateInt(PrefName.EraAutomationBehavior,(int)EraAutomationMode.SemiAutomatic);
			Prefs.UpdateString(PrefName.EraNoAutoProcessCarcCodes,"");
			EraAutoSplit.SetEnabled(false);
		}

		private sealed class Case {
			public Patient Patient=new Patient();
			public readonly Dictionary<string,Procedure> DictionaryProcs=new Dictionary<string,Procedure>();
			public readonly Dictionary<string,long> DictionaryClaimNums=new Dictionary<string,long>();
			///<summary>"this" and "B".</summary>
			public readonly Dictionary<string,long> DictionaryEtransNums=new Dictionary<string,long>();
			///<summary>The match that a link names.</summary>
			public readonly Dictionary<string,long> DictionaryAttachNums=new Dictionary<string,long>();

			public X835 Load(string era) {
				Etrans etrans=Etranss.GetEtrans(DictionaryEtransNums[era]);
				X835 x835=new X835(etrans,EtransMessageTexts.GetMessageText(etrans.EtransMessageTextNum),etrans.TranSetId835,
					Etrans835Attaches.GetForEtransNumOrClaimNums(false,etrans.EtransNum,DictionaryClaimNums.Values.ToArray()));
				return x835;
			}
		}

		private static JsonArray ReadCases() {
			using Stream stream=typeof(EraSumTableTests).Assembly.GetManifestResourceStream("era-sum-table.json")!;
			return JsonNode.Parse(stream)!["cases"]!.AsArray();
		}

		private static long AddClaim(Case eraCase,InsuranceInfo insuranceInfo,string identifier,params string[] arrayProcs) {
			Claim claim=ClaimT.CreateClaim(arrayProcs.Select(x => eraCase.DictionaryProcs[x]).ToList(),insuranceInfo,"P",identifier);
			foreach(ClaimProc claimProc in ClaimProcs.RefreshForClaim(claim.ClaimNum)) {
				claimProc.FeeBilled=eraCase.DictionaryProcs.Values.First(x => x.ProcNum==claimProc.ProcNum).ProcFee;
				claimProc.Status=ClaimProcStatus.NotReceived;
				ClaimProcs.Update(claimProc);
			}
			claim.ClaimFee=arrayProcs.Sum(x => eraCase.DictionaryProcs[x].ProcFee);
			claim.ClaimStatus="S";
			Claims.Update(claim);
			return claim.ClaimNum;
		}

		private static string MakeText(Case eraCase,bool hasProcNums,string check) {
			Era835Line MakeLine(string proc,decimal fee,decimal paid) => new Era835Line(eraCase.DictionaryProcs[proc].ProcFee==50 ? "Z0120" : "Z0220",fee,paid,hasProcNums ? eraCase.DictionaryProcs[proc].ProcNum : 0,
				("CO","45",5),("PR","2",fee-paid-5));
			string identifier=Claims.GetClaim(eraCase.DictionaryClaimNums["C"]).ClaimIdentifier;
			return Era835Builder.Build(identifier,eraCase.Patient.LName,eraCase.Patient.FName,_dateService,new List<Era835Line> { MakeLine("p1",50,5),MakeLine("p2",100,20) })
				.Replace("TRN*1*SYNCHK","TRN*1*SYNCHK"+check);
		}

		private static long AddEra(Case eraCase,string name,string text,int seconds) {
			Etrans etrans=EtransT.Insert835Etrans(text,DateTime.Today);
			DataCore.NonQ("UPDATE etrans SET DateTimeTrans=CURDATE()+INTERVAL "+(100+seconds)+" SECOND WHERE EtransNum="+POut.Long(etrans.EtransNum));
			eraCase.DictionaryEtransNums[name]=etrans.EtransNum;
			X835 x835=new X835(Etranss.GetEtrans(etrans.EtransNum),text,etrans.TranSetId835,new List<Etrans835Attach>());
			Etrans835s.Insert(new Etrans835 { EtransNum=etrans.EtransNum,TransRefNum=x835.TransRefNum,PayerName=x835.PayerName,ControlId="",PaymentMethodCode="",PatientName="" });
			return etrans.EtransNum;
		}

		private static void Match(Case eraCase,string era,string claim) {
			X835 x835=eraCase.Load(era);
			long attachNum=Claims.InsertEraSplitAttach(eraCase.DictionaryClaimNums[claim],x835.EtransSource.EtransNum,x835.ListClaimsPaid[0].ClpSegmentIndex).Etrans835AttachNum;
			if(!eraCase.DictionaryAttachNums.ContainsKey(era)) {
				eraCase.DictionaryAttachNums[era]=attachNum;
			}
		}

		private static Case Make(JsonNode jsonNodeCase) {
			_countCases++;
			string suffix="TB"+_countCases.ToString(CultureInfo.InvariantCulture);
			Case eraCase=new Case { Patient=PatientT.CreatePatient(suffix,lName:"Sample",fName:"Jane") };
			InsuranceInfo insuranceInfo=InsuranceT.AddInsurance(eraCase.Patient,"Synthetic Payer "+suffix);
			foreach((string name,string code,double fee) in new[] { ("p1","Z0120",50d),("p2","Z0220",100d),("other","Z0330",30d) }) {
				eraCase.DictionaryProcs[name]=ProcedureT.CreateProcedure(eraCase.Patient,code,ProcStat.C,"",fee,_dateService);
			}
			eraCase.DictionaryClaimNums["C"]=AddClaim(eraCase,insuranceInfo,"SUM"+suffix,"p1","p2");
			List<string> listClaims=jsonNodeCase["claims"]!.AsObject().Select(x => x.Key).ToList();
			foreach(string split in listClaims.Where(x => x=="S" || x=="T")) {
				eraCase.DictionaryClaimNums[split]=Claims.InsertSplitClaim(Claims.GetClaim(eraCase.DictionaryClaimNums["C"]),
					ClaimProcs.RefreshForClaim(eraCase.DictionaryClaimNums["C"]).FindAll(x => x.ProcNum==eraCase.DictionaryProcs["p2"].ProcNum)).ClaimNum;
			}
			if(listClaims.Contains("O")) {
				eraCase.DictionaryClaimNums["O"]=AddClaim(eraCase,insuranceInfo,"SUO"+suffix,"other");
			}
			bool hasProcNums=(bool)jsonNodeCase["lines_name_procedures"]!;
			JsonNode? jsonNodeB=jsonNodeCase["other_eras"]!.AsArray().SingleOrDefault();
			string checkB=jsonNodeB!=null && (bool)jsonNodeB["same_payment_as_this_era"]! ? "A" : "B";
			AddEra(eraCase,"this",MakeText(eraCase,hasProcNums,"A"),0);
			if(jsonNodeB!=null) {
				AddEra(eraCase,"B",MakeText(eraCase,hasProcNums,checkB),(string?)jsonNodeB["day"]=="earlier" ? -50 : 50);
				foreach(JsonNode? jsonNodeClaim in jsonNodeB["matched_with"]!.AsArray()) {
					Match(eraCase,"B",(string)jsonNodeClaim!);
				}
			}
			Match(eraCase,"this","C");
			if(listClaims.Contains("S")) {
				Match(eraCase,"this","S");
			}
			Dictionary<string,long> dictionaryPayments=new Dictionary<string,long>();
			long GetPayment(string check) {
				if(check=="none") {
					return 0;
				}
				if(!dictionaryPayments.ContainsKey(check)) {
					dictionaryPayments[check]=ClaimPayments.Insert(new ClaimPayment { CheckNum=check=="this" ? eraCase.Load("this").TransRefNum : check=="blank" ? "" : "ANOTHER",CheckDate=DateTime.Today });
				}
				return dictionaryPayments[check];
			}
			foreach(JsonNode? jsonNodeRow in jsonNodeCase["rows"]!.AsArray()) {
				long claimNum=eraCase.DictionaryClaimNums[(string)jsonNodeRow!["claim"]!];
				string proc=(string)jsonNodeRow["procedure"]!;
				string status=(string)jsonNodeRow["status"]!;
				string link=(string)jsonNodeRow["link"]!;
				ClaimProc claimProc=ClaimProcs.RefreshForClaim(claimNum).First(x => proc=="total" || x.ProcNum==eraCase.DictionaryProcs[proc].ProcNum).Copy();
				bool isNew=proc=="total" || status=="Supplemental";
				if(isNew) {
					claimProc.ClaimProcNum=0;
					claimProc.ProcNum=proc=="total" ? 0 : claimProc.ProcNum;
					claimProc.CodeSent=proc=="total" ? "" : claimProc.CodeSent;
					claimProc.FeeBilled=0;
				}
				claimProc.Status=Enum.Parse<ClaimProcStatus>(status);
				claimProc.InsPayAmt=(double)jsonNodeRow["paid"]!;
				claimProc.WriteOff=status=="Received" && !isNew ? 5 : 0;
				claimProc.ClaimPaymentNum=GetPayment((string)jsonNodeRow["check"]!);
				claimProc.Etrans835AttachNum=link=="none" ? 0 : eraCase.DictionaryAttachNums[link];
				if(isNew) {
					ClaimProcs.Insert(claimProc);
				}
				else {
					ClaimProcs.Update(claimProc);
				}
				if(status!="NotReceived") {
					DataCore.NonQ("UPDATE claim SET ClaimStatus='R' WHERE ClaimNum="+POut.Long(claimNum));
				}
			}
			DataCore.NonQ("UPDATE claimproc SET SecDateEntry=CURDATE()-INTERVAL 1 DAY WHERE PatNum="+POut.Long(eraCase.Patient.PatNum));//before the ERA
			return eraCase;
		}

		///<summary>"entered", "missing" with the amount, or "look".</summary>
		private static string Say(Case eraCase,string era) {
			X835 x835=eraCase.Load(era);
			x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> listClaimProcs);
			Hx835_Claim hx835_Claim=x835.ListClaimsPaid[0];
			if(hx835_Claim.IsProcessed(listClaimProcs,listAttaches)) {
				return "entered";
			}
			decimal amount=EraAmountMissing.Get(hx835_Claim,listClaimProcs,listAttaches).Amount+EraTypedBefore.ReadOnNoClaim(x835,x835.ListClaimsPaid,listAttaches).Values.SingleOrDefault();
			return amount>0 ? "missing "+amount.ToString("F",CultureInfo.InvariantCulture) : "look";
		}

		private static decimal GetPaid(Case eraCase) {
			return (decimal)ClaimProcs.Refresh(new List<long> { eraCase.Patient.PatNum }).Where(x => x.Status==ClaimProcStatus.Received || x.Status==ClaimProcStatus.Supplemental).Sum(x => x.InsPayAmt);
		}

		[TestMethod]
		public void EveryCase_IsAsTheTableSays() {
			List<string> listDiffer=new List<string>();
			List<int> listKnownMet=new List<int>();
			foreach(JsonNode? jsonNode in ReadCases()) {
				JsonNode jsonNodeCase=jsonNode!;
				int number=(int)jsonNodeCase["case"]!;
				string expected=(string)jsonNodeCase["expected"]!;
				if(expected=="missing") {
					expected+=" "+((decimal)jsonNodeCase["missing"]!).ToString("F",CultureInfo.InvariantCulture);
				}
				Case eraCase=Make(jsonNodeCase);
				string actual=Say(eraCase,"this");
				string actualB=(string?)jsonNodeCase["expected"]=="entered" && eraCase.DictionaryEtransNums.ContainsKey("B") && !(bool)jsonNodeCase["other_eras"]![0]!["same_payment_as_this_era"]! ? Say(eraCase,"B") : "";
				if(actualB=="entered") {
					actual+=", and the other ERA too";
				}
				decimal paidBefore=GetPaid(eraCase);
				X835 x835=eraCase.Load("this");
				x835.RefreshAttachesAndClaimProcsFromDb(out List<Etrans835Attach> listAttaches,out List<Hx835_ShortClaimProc> _);
				EraAutomationResult eraAutomationResult=Etranss.TryAutoProcessEraEob(x835,listAttaches,isFullyAutomatic:false);
				decimal paid=GetPaid(eraCase);
				JsonNode jsonNodePaid=jsonNodeCase["paid_on_claims_after_auto_process"]!;
				List<decimal> listPaid=jsonNodePaid is JsonArray jsonArray ? jsonArray.Select(x => (decimal)x!).ToList() : new List<decimal> { (decimal)jsonNodePaid };
				if(!listPaid.Contains(paid)) {
					actual+=", Auto Process makes "+paid.ToString("F",CultureInfo.InvariantCulture)+" of "+paidBefore.ToString("F",CultureInfo.InvariantCulture);
				}
				if(_dictKnown.TryGetValue(number,out string? known) && known==actual) {
					listKnownMet.Add(number);
				}
				else if(actual!=expected) {
					listDiffer.Add(number+" ("+jsonNodeCase["what"]+"): the table says "+expected+(listPaid.Contains(paid) ? "" : ", "+string.Join(" or ",listPaid))+"; the program says "+actual
						+". Auto Process: "+string.Join(" | ",eraAutomationResult.ListClaimErrors.Select(x => x.Replace("\r\n"," "))));
				}
			}
			Assert.AreEqual("",string.Join("\r\n",listDiffer));
			CollectionAssert.AreEquivalent(_dictKnown.Keys.ToList(),listKnownMet,"A case that differed on purpose no longer does.");
		}
	}
}
