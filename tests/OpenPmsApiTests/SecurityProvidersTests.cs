// MA-ROUTE-SECURITY (docs/specs/api-security-practice.md, 4.7): providers once they are routed, against the fake API: Edit Provider's save as one request, the order of the list, students'
// colours, and the provider of prescriptions with an unknown prescriber. The bodies are read by the generated request types. Made-up providers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SecurityArea;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class SecurityProvidersTests {
		private const string PATH_WHOLE="/providers/5/Whole";
		private const string SAVE="POST /providers/Save";
		private SecurityKit _kit=null!;
		private Provider _provider=null!;
		private Provider _providerOld=null!;
		private ProviderEditRows _rows=null!;
		private ProviderEditRows _rowsOld=null!;
		private readonly List<string> _listConfirmed=new List<string>();

		[TestInitialize]
		public void TestInitialize() {
			_kit=new SecurityKit();
			SecurityKit.SetPref(PrefName.EasyNoClinics,"0");
			_providerOld=new Provider { ProvNum=5,Abbr="DOC",LName="Example",FName="Dee",FeeSched=53,Specialty=60,ProvColor=Color.FromArgb(-256),OutlineColor=Color.FromArgb(-16777216),ItemOrder=3,
				MI="",Suffix="",SSN="",MedicaidID="",NationalProvID="",CanadianOfficeNum="",TaxonomyCodeOverride="",CustomID="",SchedNote="",WebSchedDescript="",WebSchedImageLocation="",
				PreferredName="" };
			_provider=_providerOld.Copy();
			_rowsOld=new ProviderEditRows { ProviderClinics=new List<ProviderClinic> { MakeNumbers(0,"LIC-0"),MakeNumbers(1,"LIC-1"),MakeNumbers(3,"LIC-3") },
				ClinicChoice=new ProviderClinicChoice(false,new long[] { 1 }),
				Idents=new List<ProviderIdent> { new ProviderIdent { ProviderIdentNum=8,ProvNum=5,PayorID="P1",SuppIDType=ProviderSupplementalID.SiteNumber,IDNumber="77" } } };
			_rows=_rowsOld.Copy();
			StoreWhole();
			_kit.Api.Serve(ApiOperations.SaveProvider,call => new JsonObject { ["ProvNum"]=call.Body["ProvNum"]?.DeepClone()??31,["KeptClinicNums"]=new JsonArray() },
				call => call.Body["ProvNum"]==null ? "" : "/providers/"+call.Body["ProvNum"]+"/Whole");
		}

		[TestCleanup]
		public void TestCleanup() {
			SecurityKit.SetPref(PrefName.EasyNoClinics,"1");
			_kit.Dispose();
		}

		private static ProviderClinic MakeNumbers(long clinicNum,string license) {
			return new ProviderClinic { ProvNum=5,ClinicNum=clinicNum,StateLicense=license,DEANum="",StateRxID="",StateWhereLicensed="",CareCreditMerchantId="" };
		}

		///<summary>Provider 5 as the API has them. The numbers of clinic 3, which is hidden, are in no answer.</summary>
		private JsonObject StoreWhole(string pathWhole=PATH_WHOLE,Provider? provider=null) {
			JsonObject Numbers(string license) => new JsonObject { ["StateLicense"]=license,["DEANum"]="",["StateRxID"]="",["StateWhereLicensed"]="",["CareCreditMerchantId"]="" };
			JsonObject jsonObjectOfClinic=Numbers("LIC-1");
			jsonObjectOfClinic["ClinicNum"]=1;
			JsonObject jsonObject=new JsonObject { ["Provider"]=ApiRowValues.ToJson(ApiRowTables.Get<Provider>(),provider??_providerOld),["Defaults"]=Numbers("LIC-0"),
				["ProviderClinics"]=new JsonArray(jsonObjectOfClinic),["IsAllClinics"]=false,["IsNoClinic"]=false,["ClinicNums"]=new JsonArray(1,3),
				["Idents"]=new JsonArray(new JsonObject { ["ProviderIdentNum"]=8,["PayorID"]="P1",["SuppIDType"]="SiteNumber",["IDNumber"]="77" }),["User"]=null };
			_kit.Api.Documents[pathWhole]=jsonObject;
			return jsonObject;
		}

		private ProviderSaved? Save(Userod? userodPassword=null,long provNumInsertBefore=0,Func<ApiException,bool>? funcConfirm=null) {
			return ProviderEdit.Save(this,_provider,_providerOld,_rows,_rowsOld,userodPassword,provNumInsertBefore,_listConfirmed,
				funcConfirm??(x => throw new AssertFailedException("Asked: "+x.ConfirmReason)));
		}

		[TestMethod]
		public void OnlyWhatChanged_IsSent() {
			Assert.IsNull(Save());
			_kit.AssertRequests();
			_provider.Abbr="DOC2";
			_provider.ItemOrder=9;//never sent: the list has it
			_provider.ProvNumBillingOverride=6;
			_rows.ProviderClinics![0].DEANum="DEA-0";
			_rows.ProviderClinics[1].StateLicense="";//its only number: the row goes
			_rows.ClinicChoice=new ProviderClinicChoice(false,new long[] { 2,1 });
			_rows.Idents!.Add(new ProviderIdent { PayorID="P2",SuppIDType=ProviderSupplementalID.BlueCross,IDNumber="78" });
			Save();
			_kit.AssertBody("{'ProvNum':5,'Provider':{'Abbr':'DOC2','ProvNumBillingOverride':6},"
				+"'Defaults':{'StateLicense':'LIC-0','DEANum':'DEA-0','StateRxID':'','StateWhereLicensed':'','CareCreditMerchantId':''},'ProviderClinics':[],'ClinicNums':[1,2],"
				+"'Idents':[{'PayorID':'P1','SuppIDType':'SiteNumber','IDNumber':'77','ProviderIdentNum':8},{'PayorID':'P2','SuppIDType':'BlueCross','IDNumber':'78'}]}");
			_kit.AssertRequests("GET "+PATH_WHOLE,SAVE);
		}

		[TestMethod]
		public void WhereTheProviderWorks_IsAll_None_OrThese() {
			_rows.ClinicChoice=new ProviderClinicChoice(true,new long[] { 1 });
			Save();
			_kit.AssertBody("{'ProvNum':5,'IsAllClinics':true}");
			_rows.ClinicChoice=new ProviderClinicChoice(false,new long[0]);
			Save();
			_kit.AssertBody("{'ProvNum':5,'IsNoClinic':true}");
			_rows.ProviderClinics![1].DEANum="DEA-1";
			_rows.ClinicChoice=_rowsOld.ClinicChoice;
			Save();
			Assert.AreEqual(1,_kit.GetBody()["ProviderClinics"]!.AsArray().Count,"The numbers of the hidden clinic stay without being named.");
		}

		[TestMethod]
		public void SomebodyElsesChange_OfTheSamePart_StopsTheSave() {
			foreach((string part,Action<JsonObject> actionElsewhere,Action actionHere) in new (string,Action<JsonObject>,Action)[] {
				("Abbr",x => x["Provider"]!["Abbr"]="ELSE",() => _provider.Abbr="HERE"),
				("Defaults",x => x["Defaults"]!["DEANum"]="ELSE",() => _rows.ProviderClinics![0].StateLicense="HERE"),
				("ProviderClinics",x => x["ProviderClinics"]=new JsonArray(),() => _rows.ProviderClinics![1].StateLicense="HERE"),
				("ClinicNums",x => x["ClinicNums"]=new JsonArray(2),() => _rows.ClinicChoice=new ProviderClinicChoice(true,new long[0])),
				("Idents",x => x["Idents"]=new JsonArray(),() => _rows.Idents![0].IDNumber="HERE") })
			{
				_provider=_providerOld.Copy();
				_rows=_rowsOld.Copy();
				actionElsewhere(StoreWhole());
				actionHere();
				Assert.ThrowsExactly<ApiPreconditionFailedException>(() => Save(),part);
				_kit.AssertRequests("GET "+PATH_WHOLE);
				_provider=_providerOld.Copy();
				_rows=_rowsOld.Copy();
				_provider.Suffix="DDS";//another part
				Save();
				_kit.AssertRequests("GET "+PATH_WHOLE,SAVE);
			}
		}

		[TestMethod]
		public void ANewProvider_IsSentWhole_InTheirPlace() {
			_provider=new Provider { Abbr="NEW",LName="New",FeeSched=53,Specialty=60 };
			_providerOld=new Provider();
			_rows=new ProviderEditRows { ProviderClinics=new List<ProviderClinic> { MakeNumbers(0,"") },ClinicChoice=new ProviderClinicChoice(true,new long[0]),Idents=new List<ProviderIdent>() };
			_rowsOld=new ProviderEditRows { ProviderClinics=new List<ProviderClinic>(),ClinicChoice=new ProviderClinicChoice(true,new long[0]),Idents=new List<ProviderIdent>() };
			Save(provNumInsertBefore:5);
			Assert.AreEqual(31,_provider.ProvNum);
			JsonObject jsonObject=_kit.GetBody();
			CollectionAssert.AreEquivalent(new[] { "InsertBeforeProvNum","Provider","IsAllClinics" },jsonObject.Select(x => x.Key).ToList());
			Assert.IsFalse(jsonObject["Provider"]!.AsObject().ContainsKey("ItemOrder"));
			Assert.AreEqual("NEW",jsonObject["Provider"]!["Abbr"]!.GetValue<string>());
			_kit.AssertRequests(SAVE);
			List<Provider> listProviders=new List<Provider> { new Provider { ProvNum=1,ItemOrder=0 },new Provider { ProvNum=2,ItemOrder=4 },new Provider { ProvNum=3,ItemOrder=4 } };
			Assert.AreEqual((1L,2L,2L,0L),(ProviderEdit.GetInsertBefore(listProviders,0),ProviderEdit.GetInsertBefore(listProviders,1),ProviderEdit.GetInsertBefore(listProviders,4),
				ProviderEdit.GetInsertBefore(listProviders,5)));
		}

		///<summary>The API gives the same request its first answer, whatever hash comes with it (Idempotency-Key).</summary>
		[TestMethod]
		public void ANewInstructor_WithAnotherPassword_AfterALostAnswer_GetsIt() {
			Userod MakeUser(string password) {
				Userod userod=new Userod { PasswordIsStrong=true };
				userod.SetPassword(StartPasswords.GetContainer(password));
				return userod;
			}
			_kit.Api.IsPasswordHashIgnored=true;
			_provider=new Provider { Abbr="INS",LName="Instructor",FName="Ida",IsInstructor=true };
			_providerOld=new Provider { IsInstructor=true };
			_rows=new ProviderEditRows { UserName="ida" };
			_rowsOld=new ProviderEditRows();
			Userod userodFirst=MakeUser("Synthetic-1");
			Userod userodNext=MakeUser("Synthetic-2");
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => Save(userodFirst));
			Provider providerStored=_provider.Copy();
			providerStored.ProvNum=31;
			StoreWhole("/providers/31/Whole",providerStored)["User"]=new JsonObject { ["UserNum"]=40,["UserName"]="ida" };
			_kit.TakeRequests();
			Assert.AreEqual(31,Save(userodNext)!.ProvNum);
			_kit.AssertBody("{'ProvNum':31,'User':{'PasswordHash':'"+userodNext.Password+"','IsStrong':true}}");
			_kit.AssertRequests(SAVE,"GET /providers/31/Whole",SAVE);
			Assert.AreEqual(31,_provider.ProvNum);
			Assert.IsFalse(_kit.GetLog().Contains(userodNext.Password));
		}

		///<summary>Who may add a provider may not always change one.</summary>
		[TestMethod]
		public void ANewProvider_ChangedAfterALostAnswer_WhenTheChangeIsRefused_IsSaidToBeThere() {
			foreach(bool hasUser in new[] { false,true }) {
				_provider=new Provider { Abbr="NEW",LName="Example",FName="Nia",IsInstructor=hasUser };
				_providerOld=new Provider { IsInstructor=hasUser };
				_rows=new ProviderEditRows { UserName=hasUser ? "nia" : null };
				_rowsOld=new ProviderEditRows();
				Userod? userod=hasUser ? new Userod { PasswordIsStrong=true } : null;
				userod?.SetPassword(StartPasswords.GetContainer("Synthetic-1"));
				object window=new object();
				ProviderSaved? SaveNow() => ProviderEdit.Save(window,_provider,_providerOld,_rows,_rowsOld,userod,0,_listConfirmed,x => throw new AssertFailedException(x.ConfirmReason));
				_kit.Api.CountAnswersToLose=2;
				Assert.ThrowsExactly<ApiUnavailableException>(() => SaveNow());
				Provider providerStored=_provider.Copy();
				providerStored.ProvNum=31;
				StoreWhole("/providers/31/Whole",providerStored);
				_provider.Suffix="DDS";
				_kit.Api.ActionBeforeWrite=() => _kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(403,"forbidden","Not authorized.");
				ApiException exception=Assert.ThrowsExactly<ApiException>(() => SaveNow());
				StringAssert.StartsWith(exception.Message,"The provider was added with what you entered first"+(hasUser ? ", the password too." : ".")+" What you changed since is not saved: ");
				Assert.AreEqual(403,exception.Status);
				_kit.Api.ActionBeforeWrite=null;
				_kit.TakeRequests();
				Assert.AreEqual(31,SaveNow()!.ProvNum);
				_kit.AssertBody("{'ProvNum':31,'Provider':{'Suffix':'DDS'}}");
				Assert.AreEqual(31,_provider.ProvNum);
			}
		}

		///<summary>The form has a random part, so it is made once: else a save that got no answer would be another request the next time.</summary>
		[TestMethod]
		public void ATypedPassword_HasOneStoredForm_UntilAnotherIsTyped() {
			TypedPassword typedPassword=new TypedPassword();
			string first=typedPassword.GetContainer("Synthetic-1").ToString();
			Assert.AreEqual(first,typedPassword.GetContainer("Synthetic-1").ToString());
			PasswordContainer passwordContainer=typedPassword.GetContainer("Synthetic-2");
			Assert.AreNotEqual(first,passwordContainer.ToString());
			Assert.IsTrue(Authentication.CheckPassword("Synthetic-2",passwordContainer));
		}

		///<summary>Two users can have the same provider: only a password of the signed-in user's own goes in a session opened again for it.</summary>
		[TestMethod]
		public void AProvidersUser_IsOnesOwn_ByTheUser() {
			int countOpened=0;
			PasswordSaves.FuncOpenAgainOverride=x => {
				countOpened++;
				return _kit.Session;
			};
			StoreWhole()["User"]=new JsonObject { ["UserNum"]=40,["UserName"]="dee" };
			_rows.UserName="dee";
			_rowsOld.UserName="dee";
			foreach((long userNum,long provNumMine,int countExpected) in new[] { (40L,5L,0),(SecurityKit.UserNumMe,0L,1),(SecurityKit.UserNumMe,5L,2) }) {
				Security.CurUser.ProvNum=provNumMine;
				Userod userod=new Userod { UserNum=userNum,PasswordIsStrong=true };
				userod.SetPassword(StartPasswords.GetContainer("Synthetic-1"));
				Save(userod);
				Assert.AreEqual(countExpected,countOpened,userNum+" "+provNumMine);
			}
		}

		[TestMethod]
		public void Questions_AnsweredBefore_AreInTheRequest_AndAnotherIsAsked() {
			_provider.IsHidden=true;
			_listConfirmed.Add(ProviderEdit.REASON_SCHEDULE);
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"confirm_required","Sure?",x => x["Reason"]=ProviderEdit.REASON_CLINIC_BILLING);
			List<string> listAsked=new List<string>();
			Save(funcConfirm:x => {
				listAsked.Add(x.ConfirmReason);
				return true;
			});
			CollectionAssert.AreEqual(new[] { ProviderEdit.REASON_CLINIC_BILLING },listAsked);
			_kit.AssertBody("{'ProvNum':5,'Provider':{'IsHidden':true},'Confirm':['future_schedule','clinic_billing_provider']}");
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"confirm_required","Sure?",x => x["Reason"]="something_new");
			Assert.ThrowsExactly<ApiConfirmDeclinedException>(() => Save(funcConfirm:x => false));
		}

		[TestMethod]
		public void TheOrder_TheColors_AndTheUnknownPrescriber() {
			_kit.Api.Serve(ApiOperations.ReorderProviders,call => null);
			_kit.Api.Serve(ApiOperations.SetProviderColors,call => null);
			_kit.Api.Serve(ApiOperations.EnsureErxUnknownProvider,call => new JsonObject { ["ProvNum"]=77 });
			ProviderSaves.Reorder(new List<long> { 3,1,2 });
			_kit.AssertBody("{'ProvNums':[3,1,2]}");
			ProviderSaves.Alphabetize();
			_kit.AssertBody("{'IsAlphabetized':true}");
			ProviderSaves.SetColors(new List<long> { 4,9 },Color.FromArgb(-256),Color.FromArgb(-65536));
			_kit.AssertBody("{'ProvNums':[4,9],'ProvColor':-256,'OutlineColor':-65536}");
			Assert.AreEqual(77,ProviderSaves.EnsureErxUnknown());
			_kit.AssertRequests("POST /providers/Reorder","POST /providers/Reorder","POST /providers/SetColors","POST /providers/EnsureErxUnknown");
		}

		[TestMethod]
		public void DirectWriters_Stop_ButForTheMessagesOfOtherPrograms() {
			Action[] arrayWriters={ () => Providers.Insert(new Provider()),() => Providers.Update(new Provider()),() => Providers.Update(new Provider(),new Provider()),
				() => Providers.Delete(new Provider()),() => Providers.MoveDownBelow(new Provider()),() => Providers.UpdateItemOrders(new List<long>()),() => Providers.ClearIsInstructor(1),
				() => ProviderIdents.Insert(new ProviderIdent()),() => ProviderIdents.Update(new ProviderIdent()),() => ProviderIdents.Delete(new ProviderIdent()),() => ProviderIdents.DeleteAllForProv(1),
				() => ProviderClinics.Sync(new List<ProviderClinic>(),new List<ProviderClinic>()),() => ProviderClinics.Update(new ProviderClinic()),
				() => ProviderClinicLinks.Sync(new List<ProviderClinicLink>(),new List<ProviderClinicLink>()),() => Clinics.Insert(new Clinic()),() => Clinics.Update(new Clinic()),
				() => Clinics.Update(new Clinic(),new Clinic()),() => Clinics.Delete(new Clinic()),() => Clinics.Sync(new List<Clinic>(),new List<Clinic>()),() => ClinicPrefs.Insert(new ClinicPref()),
				() => ClinicPrefs.Update(new ClinicPref()),() => ClinicPrefs.Update(new ClinicPref(),new ClinicPref()),() => ClinicPrefs.Delete(1),
				() => ClinicPrefs.Sync(new List<ClinicPref>(),new List<ClinicPref>()),() => ReplicationServers.Insert(new ReplicationServer()),() => ReplicationServers.Update(new ReplicationServer()),
				() => ReplicationServers.DeleteObject(1) };
			foreach(Action action in arrayWriters) {
				StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(action).Message,"through the OpenPMS API");
			}
			CollectionAssert.AreEqual(new[] { "EClinicalWorks","AdminWithoutPassword","Hl7Messages","LabBridge","Wiki" },Enum.GetNames<SecurityDirect>(),"A new reason belongs in the port note.");
		}
	}
}
