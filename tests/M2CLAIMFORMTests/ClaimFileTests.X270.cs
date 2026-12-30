// What a payer is asked about a patient's coverage (X270, a 270), byte for byte, of the made-up practice of ClaimFileData (docs/port-notes/CLAIM-GOLDEN.md): the 4010 form, which every connection of the practice's own gets, and the 5010 one of
// the OpenPMS API's connection. OPMS_CLAIMFILES_RECORD=1 writes the files anew. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace M2CLAIMFORMTests {
	public partial class ClaimFileTests {
		private const string FORMAT_4010="4010";
		private const string FORMAT_5010="5010";

		///<summary>By the claim whose patient, plan and subscriber are asked about. A: the patient is the subscriber. B: a dependent. XFull: a dependent with Medicaid.</summary>
		private static List<ClaimFileCase> Get270Cases() {
			ClaimFileCase Make(string name,string claim,long provNumBill=0,Func<(string,long,string,object)[]>? funcChanged=null,params (PrefName PrefName,string Value)[] arraySettings) {
				Dictionary<PrefName,string> dictSettings=arraySettings.ToDictionary(x => x.PrefName,x => x.Value);
				dictSettings[PrefName.PracticeDefaultProv]=POut.Long(provNumBill==0 ? ClaimFileData.ProvNumGroup : provNumBill);
				return new ClaimFileCase("X270-"+name,claim) { Settings=dictSettings,FuncChanged=funcChanged??(() => Array.Empty<(string,long,string,object)>()) };
			}
			Claim claimA=ClaimFileData.DictClaims["A"];
			Claim claimB=ClaimFileData.DictClaims["B"];
			Claim claimMedicaid=ClaimFileData.DictClaims["XFull"];
			long subscriberB=InsSubs.GetOne(claimB.InsSubNum).Subscriber;
			long clearinghouseNum=PIn.Long(DataCore.GetScalar("SELECT ClearinghouseNum FROM clearinghouse WHERE ISA08='DENTICAL'"));
			(string,long,string,object)[] InClinic(params (string,long,string,object)[] arrayMore) => new (string,long,string,object)[] { ("patient",claimB.PatNum,"ClinicNum",ClaimFileData.ClinicNumNorth) }.Concat(arrayMore).ToArray();
			ClaimFileCase caseEmdeon=Make("Emdeon-DentiCal","A",0,() => new (string,long,string,object)[] { ("carrier",ClaimFileData.CarrierNumFirst,"ElectID","94146"),("clearinghouse",clearinghouseNum,"ISA08","DENTICAL"),
				("clearinghouse",clearinghouseNum,"Password","sample4a") });
			caseEmdeon.Receiver="EmdeonDental";
			ClaimFileCase caseEmdeonOther=Make("Emdeon","B");
			caseEmdeonOther.Receiver="EmdeonDental";
			return new List<ClaimFileCase> {
				Make("Subscriber","A"),
				Make("Dependent","B"),
				Make("Person-bills","B",ClaimFileData.ProvNumDana),
				Make("Person-bills-with-SSN","A",ClaimFileData.ProvNumLee,() => new (string,long,string,object)[] { ("provider",ClaimFileData.ProvNumLee,"UsingTIN",0) }),
				//The provider that the practice chose for insurance, the one who treats, and the clinic's own; with clinics the clinic's address.
				Make("Provider-of-the-practice","A",0,null,(PrefName.InsBillingProv,POut.Long(ClaimFileData.ProvNumOther))),
				Make("Provider-who-treats","A",0,null,(PrefName.InsBillingProv,"-1")),
				Make("Clinic","B",0,() => InClinic(("clinic",ClaimFileData.ClinicNumNorth,"InsBillingProv",ClaimFileData.ProvNumOther)),(PrefName.EasyNoClinics,"0")),
				Make("Clinic-practice-provider","B",0,() => InClinic(),(PrefName.EasyNoClinics,"0"),(PrefName.InsBillingProv,POut.Long(ClaimFileData.ProvNumOther))),
				Make("Billing-address","A",0,null,(PrefName.UseBillingAddressOnClaims,"1"),(PrefName.PracticeBillingAddress,"7 Billing Way"),(PrefName.PracticeBillingAddress2,""),(PrefName.PracticeBillingCity,"Billton"),
					(PrefName.PracticeBillingST,"OR"),(PrefName.PracticeBillingZip,"97014-0014")),
				Make("Medicaid-no-group","XFull",0,() => new (string,long,string,object)[] { ("insplan",claimMedicaid.PlanNum,"GroupNum","") }),
				Make("Long-names-and-signs","B",0,() => new (string,long,string,object)[] {
					("patient",subscriberB,"LName","O'Sample-Example the Very Long Last Name of a Made-up Subscriber of a Plan"),("patient",subscriberB,"FName","Carl*Example:Sample~Christopher Maximilian"),
					("patient",claimB.PatNum,"FName","José"),("patient",claimB.PatNum,"MiddleI",""),("inssub",claimB.InsSubNum,"SubscriberID","SUB-00-02 X") }),
				caseEmdeonOther,
				caseEmdeon,
				Make("Missing-birthdates","B",0,() => new (string,long,string,object)[] { ("patient",subscriberB,"Birthdate","0001-01-01"),("patient",claimB.PatNum,"Birthdate","0001-01-01") }),
				Make("Missing-group-and-IDs","A",0,() => new (string,long,string,object)[] { ("insplan",claimA.PlanNum,"GroupNum",""),("inssub",claimA.InsSubNum,"SubscriberID",""),("carrier",ClaimFileData.CarrierNumFirst,"ElectID","") }),
				Make("Missing-provider","A",0,() => new (string,long,string,object)[] { ("provider",ClaimFileData.ProvNumGroup,"SSN","99"),("provider",ClaimFileData.ProvNumGroup,"NationalProvID",""),("provider",ClaimFileData.ProvNumGroup,"LName","") }),
				Make("Missing-practice-address","A",0,null,(PrefName.PracticeAddress,""),(PrefName.PracticeCity,""),(PrefName.PracticeST,""),(PrefName.PracticeZip,"")),
				Make("Missing-clinic-address","B",0,() => InClinic(("clinic",ClaimFileData.ClinicNumNorth,"Address",""),("clinic",ClaimFileData.ClinicNumNorth,"Zip","")),(PrefName.EasyNoClinics,"0")),
			};
		}

		private static Clearinghouse Get270Receiver(ClaimFileCase claimFileCase) {
			Clearinghouse clearinghouse=_dictReceivers[claimFileCase.Receiver].Copy();
			if(claimFileCase.Receiver=="EmdeonDental") {
				clearinghouse.LoginID="SAMPLELOGIN";
				clearinghouse.Password="samplepw";
			}
			return clearinghouse;
		}

		private static object Conceal(string password) {
			Assert.IsTrue(CodeBase.Secrets.ConcealClearinghouse(password,out string concealed));
			return concealed;
		}

		private static string Write270Input(ClaimFileCase claimFileCase,string format) {
			JsonObject jsonObject=JsonNode.Parse(WriteInput(claimFileCase))!.AsObject();
			Claim claim=ClaimFileData.DictClaims[claimFileCase.Claims[0]];
			jsonObject.Remove("Claims");
			jsonObject.Remove("MedType");
			jsonObject.Insert(1,"Format",format);
			jsonObject.Insert(2,"PatNum",claim.PatNum);
			jsonObject.Insert(3,"PlanNum",claim.PlanNum);
			jsonObject.Insert(4,"InsSubNum",claim.InsSubNum);
			Clearinghouse clearinghouse=Get270Receiver(claimFileCase);
			if(clearinghouse.LoginID!="") {
				jsonObject["Receiver"]!["LoginID"]=clearinghouse.LoginID;
				jsonObject["Receiver"]!["Password"]=clearinghouse.Password;
			}
			return jsonObject.ToJsonString(ClaimFileData.Options);
		}

		///<summary>As x270Controller.RequestBenefits: who bills and where goes by the patient's clinic; what is missing is refused in Validate's words. The moment as tokens, also the day that is asked about.</summary>
		private static string Make270(ClaimFileCase claimFileCase,string format) {
			string text="";
			//The input names a password as it is; the row has it as the program stores it.
			ClaimFileCase claimFileCaseStored=new ClaimFileCase(claimFileCase.Name,claimFileCase.Claims) { Settings=claimFileCase.Settings,FuncChanged=() => claimFileCase.FuncChanged().Select(x => x.Column=="Password" ? (x.Table,x.Key,x.Column,Conceal((string)x.Value)) : x).ToArray() };
			InCase(claimFileCaseStored,() => {
				Claim claim=ClaimFileData.DictClaims[claimFileCase.Claims[0]];
				Patient patient=Patients.GetPat(claim.PatNum);
				InsPlan insPlan=InsPlans.GetPlan(claim.PlanNum,null);
				InsSub insSub=InsSubs.GetOne(claim.InsSubNum);
				Patient patientSubscriber=Patients.GetPat(insSub.Subscriber);
				Carrier carrier=Carriers.GetCarrier(insPlan.CarrierNum);
				Clinic clinic=Clinics.GetClinic(patient.ClinicNum);
				Provider providerBill=Providers.GetProv(Providers.GetBillingProvNum(patient.PriProv,patient.ClinicNum));
				Clearinghouse clearinghouse=Get270Receiver(claimFileCase);
				clearinghouse.CommBridge=format==FORMAT_5010 ? EclaimsCommBridge.OpenPmsApi : EclaimsCommBridge.None;
				string missing=X270.Validate(clearinghouse,carrier,providerBill,clinic,insPlan,patientSubscriber,insSub,patient);
				if(missing!="") {
					text="REFUSED: "+missing+"\r\n";
					return;
				}
				text=WithoutTheMoment(X270.GenerateMessageText(clearinghouse,carrier,providerBill,clinic,insPlan,patientSubscriber,insSub,patient,() => BATCH_NUM));
				foreach(string qualifier in new[] { "307","291" }) {
					text=text.Replace("DTP*"+qualifier+"*D8*"+DateTime.Today.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+"~","DTP*"+qualifier+"*D8*@DTP03@~");
				}
			});
			return text;
		}

		[TestMethod]
		public void X270_ByteForByte() {
			List<string> listProblems=new List<string>();
			foreach(ClaimFileCase claimFileCase in Get270Cases()) {
				foreach(string format in new[] { FORMAT_4010,FORMAT_5010 }) {
					if(format==FORMAT_5010 && (claimFileCase.Name.Contains("Missing") || claimFileCase.Receiver!="Standard")) {
						continue;//the same words, and a receiver of the 4010 form alone
					}
					string name=claimFileCase.Name.Replace("X270-","X270-"+(claimFileCase.Name.Contains("Missing") ? "" : format+"-"));
					Check(name+".json",Write270Input(claimFileCase,format),listProblems);
					Check(name+".txt",Make270(claimFileCase,format),listProblems);
				}
			}
			Finish(listProblems);
		}

		///<summary>A dependent whose plan has no group number, as Medicaid's: the 4010 form had a REF without its number. The count of the segments goes with it.</summary>
		[TestMethod]
		public void X270_WithoutAGroupNumber_HasNoSegmentForIt() {
			foreach(string format in new[] { FORMAT_4010,FORMAT_5010 }) {
				string text=Make270(Get270Cases().Single(x => x.Name=="X270-Medicaid-no-group"),format);
				Assert.IsFalse(text.Contains("REF*6P"),text);
				string[] arrayLines=text.Split(_arrayTerminators,StringSplitOptions.RemoveEmptyEntries);
				int idxStart=Array.FindIndex(arrayLines,x => x.StartsWith("ST*",StringComparison.Ordinal));
				int idxEnd=Array.FindIndex(arrayLines,x => x.StartsWith("SE*",StringComparison.Ordinal));
				Assert.AreEqual((idxEnd-idxStart+1).ToString(CultureInfo.InvariantCulture),arrayLines[idxEnd].Split('*')[1],text);
			}
		}
	}
}
