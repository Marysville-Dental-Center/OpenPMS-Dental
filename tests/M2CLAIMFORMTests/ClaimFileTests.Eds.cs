// What EDS is told of a claim whose attachments are sent to it or asked about (EDS.GetAttachmentID, EDS.ValidateClaim), byte for byte, of the made-up practice of ClaimFileData (docs/port-notes/CLAIM-GOLDEN.md), without the sign-in, which is
// a header. Nothing goes over the network: only the text is made. OPMS_CLAIMFILES_RECORD=1 writes the files anew. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Eclaims;

namespace M2CLAIMFORMTests {
	public partial class ClaimFileTests {
		private const string METHOD_ATTACHMENT="CreateGetAttachmentIdJSON";
		private const string METHOD_CHECK="CreateValidateAttachmentJSON";

		private static List<(ClaimFileCase Case,string Method)> GetEdsCases() {
			long clearinghouseNum=PIn.Long(DataCore.GetScalar("SELECT ClearinghouseNum FROM clearinghouse WHERE ISA08='EDS' ORDER BY ClearinghouseNum LIMIT 1"));
			(ClaimFileCase,string) Make(string name,string claim,string method,Func<(string,long,string,object)[]>? funcChanged=null,params (PrefName PrefName,string Value)[] arraySettings) {
				return (new ClaimFileCase((method==METHOD_CHECK ? "EDS-check-" : "EDS-attachment-")+name,claim) { Settings=arraySettings.ToDictionary(x => x.PrefName,x => x.Value),
					FuncChanged=() => new (string,long,string,object)[] { ("clearinghouse",clearinghouseNum,"CommBridge",(int)EclaimsCommBridge.EDS),("clearinghouse",clearinghouseNum,"LocationID","LOC0001") }
						.Concat(funcChanged?.Invoke()??Array.Empty<(string,long,string,object)>()).ToArray() },method);
			}
			(string,long,string,object)[] InClinic(string claim,int useBilling) => new (string,long,string,object)[] { ("claim",Num(claim),"ClinicNum",ClaimFileData.ClinicNumNorth),
				("clinic",ClaimFileData.ClinicNumNorth,"UseBillAddrOnClaims",useBilling) };
			(PrefName,string) clinics=(PrefName.EasyNoClinics,"0");
			long GetPatPlanNum(int ordinal) => PatPlans.Refresh(ClaimFileData.DictClaims["B"].PatNum).Single(x => x.Ordinal==ordinal).PatPlanNum;
			return new List<(ClaimFileCase,string)> {
				Make("primary","A",METHOD_ATTACHMENT),
				Make("secondary","B",METHOD_ATTACHMENT),
				Make("primary-of-two","B-first",METHOD_ATTACHMENT),
				Make("coverage-dropped","B",METHOD_ATTACHMENT,() => new (string,long,string,object)[] { ("patplan",GetPatPlanNum(1),"PatNum",999999),("patplan",GetPatPlanNum(2),"PatNum",999999) }),
				Make("clinic","B",METHOD_ATTACHMENT,() => InClinic("B",0),clinics),
				Make("clinic-billing-address","B",METHOD_ATTACHMENT,() => InClinic("B",1),clinics),
				Make("billing-address","A",METHOD_ATTACHMENT,null,(PrefName.UseBillingAddressOnClaims,"1"),(PrefName.PracticeBillingAddress,"7 Billing Way"),(PrefName.PracticeBillingCity,"Billton"),(PrefName.PracticeBillingST,"OR"),
					(PrefName.PracticeBillingZip,"97014-0014")),
				Make("no-date","A",METHOD_ATTACHMENT,() => new (string,long,string,object)[] { ("claim",Num("A"),"DateService","0001-01-01") }),
				Make("long-identifier-and-signs","A",METHOD_ATTACHMENT,() => new (string,long,string,object)[] { ("claim",Num("A"),"ClaimIdentifier","5012/6012-SAMPLE-ID-0001"),
					("provider",ClaimFileData.ProvNumGroup,"LName","O'Brien \"Sample\" & Søn Dental") }),
				Make("missing-TIN","A",METHOD_ATTACHMENT,() => new (string,long,string,object)[] { ("provider",ClaimFileData.ProvNumGroup,"UsingTIN",0) }),
				Make("missing-subscriber","A",METHOD_ATTACHMENT,() => new (string,long,string,object)[] { ("inssub",ClaimFileData.DictClaims["A"].InsSubNum,"Subscriber",999999) }),
				Make("missing-insurance","A",METHOD_ATTACHMENT,() => new (string,long,string,object)[] { ("claim",Num("A"),"InsSubNum",999999) }),
				Make("missing-zip","A",METHOD_ATTACHMENT,null,(PrefName.PracticeZip,"97000")),
				Make("one-payer","A",METHOD_CHECK),
				Make("two-payers","B",METHOD_CHECK,() => new (string,long,string,object)[] { ("claimproc",RowNum("B",1),"PlanNum",ClaimFileData.DictClaims["B-first"].PlanNum) }),
				Make("clinic","B",METHOD_CHECK,() => InClinic("B",0),clinics),
			};
		}

		private static string MakeEds(ClaimFileCase claimFileCase,string method) {
			string text="";
			InCase(claimFileCase,() => {
				try {
					text=(string)typeof(EDS).GetMethod(method,BindingFlags.Static|BindingFlags.NonPublic)!.Invoke(null,new object[] { Claims.GetClaim(Num(claimFileCase.Claims[0])) })!;
				}
				catch(TargetInvocationException ex) when(ex.InnerException is ODException odException) {
					text="REFUSED: "+odException.Message;
				}
			});
			//The day on which EDS is asked.
			return text.Replace("\"date\":\""+DateTime.Today.ToString("MM/dd/yyyy",CultureInfo.InvariantCulture)+"\"","\"date\":\"@TODAY@\"");
		}

		[TestMethod]
		public void Eds_ByteForByte() {
			List<string> listProblems=new List<string>();
			foreach((ClaimFileCase claimFileCase,string method) in GetEdsCases()) {
				Check(claimFileCase.Name+".json",WriteInput(claimFileCase,isX12:false),listProblems);
				Check(claimFileCase.Name+".txt",MakeEds(claimFileCase,method),listProblems);
			}
			Finish(listProblems);
		}

		///<summary>The subscriber was that of the patient's first coverage: a secondary claim had the first insurance's subscriber and number beside the second one's payer, and a patient without a coverage now stopped it with an error.</summary>
		[TestMethod]
		public void Eds_IsToldTheClaimsOwnSubscriber() {
			string Make(string name) => GetEdsCases().Where(x => x.Case.Name=="EDS-attachment-"+name).Select(x => MakeEds(x.Case,x.Method)).Single();
			JsonNode Get(string name) => JsonNode.Parse(Make(name))!;
			foreach((string name,string insuredId,string firstName,string payerId) in new[] { ("secondary","SUB-0002","Carl","ZZ102"),("primary-of-two","SUB-0001","Ava","ZZ101"),("coverage-dropped","SUB-0002","Carl","ZZ102") }) {
				JsonObject jsonObject=Get(name).AsObject();
				string Read(string member) => jsonObject.Single(x => string.Equals(x.Key,member,StringComparison.OrdinalIgnoreCase)).Value!.ToString();
				Assert.AreEqual((insuredId,firstName,payerId),(Read("InsuredId"),Read("InsuredFirstName"),Read("PayerId")),name);
			}
			foreach(string name in new[] { "missing-subscriber","missing-insurance" }) {
				StringAssert.Contains(Make(name),"Insurance subscriber not found",name);
			}
			StringAssert.StartsWith(Make("missing-zip"),"REFUSED:");
			StringAssert.Contains(Make("primary"),"\"970001234\"","Nine digits, however the zip code is written.");
		}
	}
}
