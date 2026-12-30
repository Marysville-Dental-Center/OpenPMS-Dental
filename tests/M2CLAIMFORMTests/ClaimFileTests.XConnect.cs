// What XConnect's online check of DentalXChange is asked about a claim (XConnect.ValidateClaim), byte for byte, of the made-up practice of ClaimFileData (docs/port-notes/CLAIM-GOLDEN.md). Nothing goes over the
// network: a stand-in takes the request. OPMS_CLAIMFILES_RECORD=1 writes the files anew. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace M2CLAIMFORMTests {
	public partial class ClaimFileTests {
		private sealed class XConnectHandler:HttpMessageHandler {
			public readonly List<string> ListBodies=new List<string>();

			protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage httpRequestMessage,CancellationToken cancellationToken) {
				ListBodies.Add(await httpRequestMessage.Content!.ReadAsStringAsync(cancellationToken).ConfigureAwait(false));
				return new HttpResponseMessage { Content=new StringContent("{}",Encoding.UTF8,"application/json") };
			}
		}

		private static long RowNum(string claim,int lineNumber) => ClaimProcs.RefreshForClaim(Num(claim)).Single(x => x.LineNumber==lineNumber).ClaimProcNum;

		private static List<ClaimFileCase> GetXConnectCases() {
			ClaimFileCase Make(string name,string claim,params (string Column,object Value)[] arrayOfClaim) {
				return new ClaimFileCase("XConnect-"+name,claim) { FuncChanged=() => arrayOfClaim.Select(x => ("claim",Num(claim),x.Column,x.Value)).ToArray() };
			}
			ClaimFileCase claimFileCaseByProcedure=Make("B-paid-by-procedure","B");
			claimFileCaseByProcedure.Settings=Cob(EclaimCobInsPaidBehavior.ProcedureLevel);
			ClaimFileCase claimFileCaseBilling=Make("A-billing-address","A");
			claimFileCaseBilling.Settings=new Dictionary<PrefName,string> { { PrefName.UseBillingAddressOnClaims,"1" },{ PrefName.PracticeBillingAddress,"7 Billing Way" },{ PrefName.PracticeBillingCity,"Billton" },
				{ PrefName.PracticeBillingST,"OR" },{ PrefName.PracticeBillingZip,"97014-0014" } };
			ClaimFileCase claimFileCaseClinicBilling=new ClaimFileCase("XConnect-A-clinic-billing-address","A") { FuncChanged=() => new (string,long,string,object)[] {
				("claim",Num("A"),"ClinicNum",ClaimFileData.ClinicNumNorth),("clinic",ClaimFileData.ClinicNumNorth,"UseBillAddrOnClaims",1),("clinic",ClaimFileData.ClinicNumNorth,"PayToAddress","") },
				Settings=new Dictionary<PrefName,string> { { PrefName.PracticePayToAddress,"1 Pay Way" },{ PrefName.PracticePayToCity,"Payton" },{ PrefName.PracticePayToST,"OR" },{ PrefName.PracticePayToZip,"97015-0015" } } };
			return new List<ClaimFileCase> {
				Make("A","A"),
				Make("A-attachment-note","A",("AttachmentID","NEA#1234567"),("AttachedFlags","Mail,Note"),("ClaimNote","Synthetic note.\r\nIts second line."),("Narrative","Synthetic narrative")),
				claimFileCaseBilling,
				Make("A-clinic","A",("ClinicNum",ClaimFileData.ClinicNumNorth)),
				claimFileCaseClinicBilling,
				Make("B","B"),
				claimFileCaseByProcedure,
				Make("B-tertiary","B",("ClaimType","Other")),
				Make("Full","XFull"),
				Make("Full-void","XFull",("CorrectionType",(int)ClaimCorrectionType.Void)),
				Make("Full-medical","XFull",("MedType",(int)EnumClaimMedType.Medical)),
				Make("Ortho","Ortho"),
				Make("Prosthesis-replaced","Prosthesis"),
				Make("Predetermination","Predetermination"),
				new ClaimFileCase("XConnect-A-practice-name","A") { FuncChanged=() => new (string,long,string,object)[] { ("provider",ClaimFileData.ProvNumGroup,"LName","O'Brien \"Sample\" Dental") } },
				//10.1 and 11.5 are the whole fee, and 4.4, 11.5 and 33.3 are 49.2: neither is so when fractions of a double are added.
				new ClaimFileCase("XConnect-B-cents","B") { FuncChanged=() => new (string,long,string,object)[] {
					("claimproc",RowNum("B",1),"FeeBilled",21.6),("claimproc",RowNum("B-first",1),"WriteOff",10.1),("claimproc",RowNum("B-first",1),"DedApplied",0),("claimproc",RowNum("B-first",1),"InsPayAmt",11.5),
					("claimproc",RowNum("B-first",2),"InsPayAmt",33.3),("claimproc",RowNum("B-first",0),"InsPayAmt",4.4) } },
				Make("Missing-providers","A",("ProvBill",999999),("ProvTreat",999999)),
				new ClaimFileCase("XConnect-Missing-subscriber","A") { FuncChanged=() => new (string,long,string,object)[] { ("inssub",ClaimFileData.DictClaims["A"].InsSubNum,"Subscriber",999999) } },
				new ClaimFileCase("XConnect-Missing-procedure","A") { FuncChanged=() => new (string,long,string,object)[] { ("claimproc",RowNum("A",2),"ProcNum",999999) } },
				new ClaimFileCase("XConnect-Missing-patient","B") { FuncChanged=() => new (string,long,string,object)[] { ("patient",ClaimFileData.DictClaims["B"].PatNum,"PatNum",999999) } },
				new ClaimFileCase("XConnect-Missing-other-subscriber","B") { FuncChanged=() => new (string,long,string,object)[] {
					("patplan",PatPlans.Refresh(ClaimFileData.DictClaims["B"].PatNum).Single(x => x.Ordinal==1).PatPlanNum,"InsSubNum",999999) } },
				new ClaimFileCase("XConnect-Missing-several","B") { FuncChanged=() => new (string,long,string,object)[] {
					("claimproc",RowNum("B",1),"ProcNum",999998),("claimproc",RowNum("B",3),"ProcNum",999999),("insplan",ClaimFileData.DictClaims["B-first"].PlanNum,"CarrierNum",999999),("claim",Num("B"),"ProvTreat",999999) } },
				new ClaimFileCase("XConnect-Missing-coverage","B") { FuncChanged=() => new (string,long,string,object)[] { ("insplan",ClaimFileData.DictClaims["B-first"].PlanNum,"CarrierNum",999999) } },
			};
		}

		///<summary>func gets one case's request, or the words in which the program refuses to ask.</summary>
		private static void WithXConnect(Action<Func<ClaimFileCase,string>> action) {
			XConnectHandler xConnectHandler=new XConnectHandler();
			XConnect.HttpHandlerForTests=xConnectHandler;
			DataCore.NonQ("UPDATE clearinghouse SET LocationID='sample-key'");
			string clearinghouseNumMedical=PrefC.GetString(PrefName.ClearinghouseDefaultMed);
			Prefs.UpdateString(PrefName.ClearinghouseDefaultMed,PrefC.GetString(PrefName.ClearinghouseDefaultDent));//whose file it is does not change the request
			try {
				action(claimFileCase => {
					string text="";
					InCase(claimFileCase,() => {
						xConnectHandler.ListBodies.Clear();
						try {
							XConnect.ValidateClaim(Claims.GetClaim(Num(claimFileCase.Claims[0])));
							text=xConnectHandler.ListBodies.Single();
						}
						catch(ODException ex) {
							text="REFUSED: "+ex.Message;
						}
					});
					return text;
				});
			}
			finally {
				XConnect.HttpHandlerForTests=null;
				DataCore.NonQ("UPDATE clearinghouse SET LocationID=''");
				Prefs.UpdateString(PrefName.ClearinghouseDefaultMed,clearinghouseNumMedical);
				string where=" WHERE Etype IN ("+POut.Int((int)EtransType.Claim_XConnect)+","+POut.Int((int)EtransType.ClaimAck_XConnect)+")";
				DataCore.NonQ("DELETE FROM etransmessagetext WHERE EtransMessageTextNum IN (SELECT EtransMessageTextNum FROM etrans"+where+")");
				DataCore.NonQ("DELETE FROM etrans"+where);
				Cache.Refresh(InvalidType.AllLocal);
			}
		}

		[TestMethod]
		public void XConnect_ByteForByte() {
			List<string> listProblems=new List<string>();
			WithXConnect(func => {
				foreach(ClaimFileCase claimFileCase in GetXConnectCases()) {
					Check(claimFileCase.Name+".json",WriteInput(claimFileCase,isX12:false),listProblems);
					Check(claimFileCase.Name+".txt",func(claimFileCase),listProblems);
				}
			});
			Finish(listProblems);
		}

		private static JsonArray GetItems(string request) => JsonNode.Parse(request)!["claim"]!["items"]!.AsArray();

		///<summary>What the files say by themselves: names as they are, whole cents and no rest of nothing, each procedure's own diagnoses, the marital status, and what is gone in words.</summary>
		[TestMethod]
		public void XConnect_IsToldWhatIsStored() {
			WithXConnect(func => {
				string Ask(string name) => func(GetXConnectCases().Single(x => x.Name=="XConnect-"+name));
				StringAssert.Contains(JsonNode.Parse(Ask("A-practice-name"))!["claim"]!["providers"]![0]!["addresses"]![0]!["organizationName"]!.ToString(),"O'Brien");
				string cents=Ask("B-cents");
				Assert.IsFalse(Regex.IsMatch(cents,@"\.\d{3,}|[eE]-\d"),cents);
				Assert.AreEqual("49.2",JsonNode.Parse(cents)!["claim"]!["additionalSubscribers"]![0]!["payer"]!["coordinationOfBenefits"]!["amountPaid"]!.ToJsonString());
				CollectionAssert.AreEqual(new[] { "45" },GetItems(cents)[0]!["adjustments"]!.AsArray().Select(x => x!["adjustmentDetails"]![0]!["reasonCode"]!.ToString()).ToArray(),"Nothing is left for the patient.");
				string full=Ask("Full");
				Assert.AreEqual("[\"K02.9\",\"K05.10\",\"K08.109\"]",JsonNode.Parse(full)!["claim"]!["diagnosisCodes"]!.ToJsonString());
				Assert.AreEqual("[1,2] [2,3] []",string.Join(" ",GetItems(full).Take(3).Select(x => x!["diagnosisPointers"]!.ToJsonString())));
				Assert.AreEqual("[1,2] [2,3] [1]",string.Join(" ",GetItems(Ask("Full-medical")).Take(3).Select(x => x!["diagnosisPointers"]!.ToJsonString())),"As the lines of a medical claim's file.");
				Assert.AreEqual("[]",GetItems(Ask("A"))[0]!["diagnosisPointers"]!.ToJsonString());
				Assert.AreEqual("M",JsonNode.Parse(full)!["claim"]!["patient"]!["maritalStatus"]!.ToString());
				Assert.AreEqual("S",JsonNode.Parse(full)!["claim"]!["subscriber"]!["maritalStatus"]!.ToString());
				foreach((string name,string text) in new[] { ("Missing-providers","the billing provider, the treating provider."),("Missing-subscriber","the subscriber of the insurance."),
					("Missing-patient","the patient."),("Missing-other-subscriber","the subscriber of the patient's other coverage."),("Missing-procedure","the procedure Z0002."),("Missing-several","the treating provider, the insurance plan or the insurance company of the patient's other coverage, the procedure Z0001, the procedure Z0004."),("Missing-coverage","the insurance plan or the insurance company of the patient's other coverage.") })
				{
					Assert.AreEqual("REFUSED: DentalXChange was not asked about this claim, because these are gone from the database: "+text,Ask(name),name);
				}
			});
		}
	}
}
