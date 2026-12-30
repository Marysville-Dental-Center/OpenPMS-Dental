// A program link's setting whose value the OpenPMS API does not tell (docs/specs/api-rows.md, section 3): a credential, or a high security setting for a user who
// may not see it. Its row says so (IsMasked or IsHighSecurity); any other setting without its value makes the answer unusable. The link's other settings stay usable,
// whoever asks whether the credential is entered gets an answer, and only whoever reads it is stopped, by an error with the setting's name.
// The rows are the caches', filled here as the API's answers fill them; no database exists in this suite. Every credential is a made-up word.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.Workflow;
using OpenPmsDentalBusiness.PostcardMania;
using OpenPmsDentalBusiness.Qbo;
using OpenPmsDentalBusiness.VendorDirect;
using OpenPmsDentalBusiness.VendorDirect.GlobalPayments;
using OpenPmsDentalBusiness.VendorDirect.ProgramLinks;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>Settings as the API's list gives them, for the caches.</summary>
	public static class UntoldSettings {
		private static readonly ApiRowTable _apiRowTable=ApiReferenceLists.Get("ProgramProperties").Table;

		public static JsonObject ToJson(ProgramProperty programProperty) {
			return ApiRowValues.ToJson(_apiRowTable,programProperty);
		}

		public static ProgramProperty FromJson(JsonObject jsonObject) {
			return (ProgramProperty)ApiRowValues.FromRead(_apiRowTable,jsonObject,"getReferenceData");
		}

		///<summary>The setting without its value.</summary>
		public static ProgramProperty Make(long key,long programNum,string desc,long clinicNum) {
			JsonObject jsonObject=ToJson(new ProgramProperty { ProgramPropertyNum=key,ProgramNum=programNum,PropertyDesc=desc,PropertyValue="",ComputerName="",ClinicNum=clinicNum,
				IsMasked=true,IsHighSecurity=true });
			jsonObject.Remove("PropertyValue");
			return FromJson(jsonObject);
		}

		public static void FillCache(List<ProgramProperty> listProperties) {
			((IRowsCache)typeof(ProgramProperties).GetField("_programPropertyCache",BindingFlags.NonPublic|BindingFlags.Static)!.GetValue(null)!)
				.FillFromRows(listProperties.Cast<TableBase>().ToList());
		}

		///<summary>An earlier test may have left a few preferences: all are needed here, "0" each but no clinics. Returns those that were there, for RestorePrefs.</summary>
		public static List<Pref>? FillPrefs() {
			List<Pref>? listPrefsBefore=Prefs.DictIsNull() ? null : Enum.GetNames<PrefName>().Where(x => Prefs.GetContainsKey(x)).Select(x => Prefs.GetOne(x)).ToList();
			Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(Enum.GetNames<PrefName>().Select(x => new Pref { PrefName=x,ValueString=x==nameof(PrefName.EasyNoClinics) ? "1" : "0" }).ToList()));
			return listPrefsBefore;
		}

		public static void RestorePrefs(List<Pref>? listPrefsBefore) {
			if(listPrefsBefore==null) {
				Prefs.ClearCache();
				return;
			}
			Prefs.FillCacheFromTable(B.Crud.PrefCrud.ListToTable(listPrefsBefore));
		}
	}

	[TestClass]
	public class UntoldSettingsTests {
		private readonly List<ProgramProperty> _listProperties=new List<ProgramProperty>();
		private readonly List<B.Program> _listPrograms=new List<B.Program>();
		private List<Pref>? _listPrefsBefore;

		[TestInitialize]
		public void TestInitialize() {
			_listPrefsBefore=UntoldSettings.FillPrefs();
		}

		[TestCleanup]
		public void TestCleanup() {
			_listProperties.Clear();
			_listPrograms.Clear();
			FillCaches();
			UntoldSettings.RestorePrefs(_listPrefsBefore);
		}

		#region The rows
		private void FillCaches() {
			Programs.FillCacheFromTable(B.Crud.ProgramCrud.ListToTable(_listPrograms,"Program"));
			UntoldSettings.FillCache(_listProperties);
		}

		///<summary>An enabled link: its told settings (name, value), and the names of those that are not told.</summary>
		private long AddLink(ProgramName programName,(string desc,string value)[] arrayTold,params string[] arrayUntold) {
			long programNum=_listPrograms.Count+1;
			_listPrograms.Add(new B.Program { ProgramNum=programNum,ProgName=programName.ToString(),ProgDesc=programName.ToString(),Enabled=true });
			foreach((string desc,string value) in arrayTold) {
				_listProperties.Add(new ProgramProperty { ProgramPropertyNum=_listProperties.Count+1,ProgramNum=programNum,PropertyDesc=desc,PropertyValue=value,ComputerName="" });
			}
			foreach(string desc in arrayUntold) {
				_listProperties.Add(UntoldSettings.Make(_listProperties.Count+1,programNum,desc,0));
			}
			FillCaches();
			return programNum;
		}

		///<summary>Reading it is an error that names the setting.</summary>
		private static void AssertLoud(string desc,Func<object?> funcRead) {
			string message=Assert.ThrowsExactly<ColumnNotKnownException>(() => { funcRead(); }).Message;
			StringAssert.Contains(message,"ProgramProperty.PropertyValue of "+desc);
		}
		#endregion The rows

		///<summary>The Payment and Insurance Payment windows show X-Charge when its user name and password are entered.</summary>
		[TestMethod]
		public void WhetherItIsEntered_IsAnsweredWithoutTheValue_ForThatClinicAlone() {
			long programNum=AddLink(ProgramName.Xcharge,new[] { ("Username","front"),("XWebID","") },"Password");
			Assert.IsTrue(ProgramProperties.IsEntered(programNum,"Password",0),"Not told.");
			Assert.IsTrue(ProgramProperties.IsEntered(programNum,"Username",0));
			Assert.IsFalse(ProgramProperties.IsEntered(programNum,"XWebID",0),"Told, and empty.");
			Assert.IsFalse(ProgramProperties.IsEntered(programNum,"TerminalID",0),"No such row.");
			Assert.IsFalse(ProgramProperties.IsEntered(programNum,"Password",5),"As GetPropVal: a clinic without a row of its own has none.");
			Assert.AreEqual("",ProgramProperties.GetPropVal(programNum,"Password",5));
		}

		#region What an answer may leave out
		[TestMethod]
		public void AValueIsMissing_OnlyWhereTheRowSaysSo_ElseTheAnswerIsUnusable() {
			ProgramProperty MakeRow(bool isMasked,bool isHighSecurity) => new ProgramProperty { ProgramPropertyNum=1,ProgramNum=2,PropertyDesc="API Key",PropertyValue="word",ComputerName="",
				IsMasked=isMasked,IsHighSecurity=isHighSecurity };
			foreach(bool isNull in new[] { false,true }) {
				foreach((bool isMasked,bool isHighSecurity) in new[] { (true,true),(true,false),(false,true),(false,false) }) {
					JsonObject jsonObject=UntoldSettings.ToJson(MakeRow(isMasked,isHighSecurity));
					jsonObject.Remove("PropertyValue");
					if(isNull) {
						jsonObject["PropertyValue"]=null;
					}
					if(!isMasked && !isHighSecurity) {
						Assert.AreEqual("invalid_answer",Assert.Throws<ApiException>(() => UntoldSettings.FromJson(jsonObject)).Code);
						continue;
					}
					ProgramProperty programProperty=UntoldSettings.FromJson(jsonObject);
					Assert.IsFalse(programProperty.IsValueTold());
					AssertLoud("API Key",() => programProperty.PropertyValue);
				}
			}
			//Another column that is missing, and an answer that does not say what the row is: unusable.
			foreach(string column in new[] { "PropertyDesc","IsMasked" }) {
				JsonObject jsonObject=UntoldSettings.ToJson(MakeRow(false,false));
				jsonObject.Remove("PropertyValue");
				jsonObject.Remove(column);
				Assert.AreEqual("invalid_answer",Assert.Throws<ApiException>(() => UntoldSettings.FromJson(jsonObject)).Code,column);
			}
		}

		///<summary>IsMasked and IsHighSecurity are stored columns: a value that is told is that value, also an empty one.</summary>
		[TestMethod]
		public void AValueThatIsTold_IsRead_WhateverTheRowSays() {
			foreach(string value in new[] { "word","" }) {
				ProgramProperty programProperty=UntoldSettings.FromJson(UntoldSettings.ToJson(new ProgramProperty { ProgramPropertyNum=1,ProgramNum=2,PropertyDesc="API Key",PropertyValue=value,ComputerName="",IsMasked=true,
					IsHighSecurity=true }));
				Assert.IsTrue(programProperty.IsValueTold());
				Assert.AreEqual(value,programProperty.PropertyValue);
			}
		}

		[TestMethod]
		public void OnceTyped_OrEmptiedOnPurpose_ItIsKnown() {
			ProgramProperty programProperty=UntoldSettings.Make(1,2,"API Key",0);
			Assert.IsFalse(programProperty.Copy().IsValueTold(),"A copy says the same.");
			programProperty.SetValueTyped("");
			Assert.IsTrue(programProperty.IsValueTold());
			Assert.AreEqual("",programProperty.PropertyValue);
		}
		#endregion What an answer may leave out

		#region The link's other settings
		[TestMethod]
		public void OneCredentialNotTold_LeavesTheLinksOtherSettingsUsable() {
			long programNum=AddLink(ProgramName.PayConnect,new[] { ("Program Version","2"),("PaymentType","44") },"API Secret");
			Assert.AreEqual(3,ProgramProperties.GetForProgram(programNum).Count);
			Assert.AreEqual(3,ProgramProperties.GetWhere(x => x.ProgramNum==programNum).Count);
			Assert.AreEqual("2",ProgramProperties.GetPropVal(programNum,"Program Version"));
			Assert.AreEqual("44",ProgramProperties.GetValOrDefault(programNum,"PaymentType",5));
			Assert.IsFalse(ProgramProperties.GetFirstOrDefault(x => x.PropertyDesc=="API Secret").IsValueTold());
			AssertLoud("API Secret",() => ProgramProperties.GetPropVal(programNum,"API Secret"));
			AssertLoud("API Secret",() => ProgramProperties.GetValOrDefault(programNum,"API Secret",5));
			Assert.IsNull(ProgramProperties.GetRowOrDefault(programNum,"No such setting",0));
			Assert.IsTrue(ProgramProperties.IsStoredEncrypted(ProgramProperties.GetRowOrDefault(programNum,"API Secret",0)));
		}

		///<summary>"Is one entered?" has an answer of its own; only the value itself is an error.</summary>
		[TestMethod]
		public void ASecretThatWasNotTold_IsNeitherEmptyNorUnreadable() {
			long programNum=AddLink(ProgramName.PaySimple,new[] { ("Blank","") },"Key");
			SecretReadResult secretReadResult=VendorCredentials.ReadSecret(programNum,"Key",0,LegacyPolicy.RejectPlaintext);
			Assert.AreEqual(SecretReadStatus.NotTold,secretReadResult.Status);
			Assert.IsTrue(secretReadResult.IsEnteredOrNotTold);
			Assert.IsFalse(secretReadResult.NeedsReentry);
			Assert.IsFalse(secretReadResult.NeedsReEncrypt);
			AssertLoud("Key",() => secretReadResult.PlainText);
			AssertLoud("Key",() => secretReadResult.HasValue);
			foreach(string desc in new[] { "Blank","No such setting" }) {
				secretReadResult=VendorCredentials.ReadSecret(programNum,desc,0,LegacyPolicy.RejectPlaintext);
				Assert.AreEqual(SecretReadStatus.Blank,secretReadResult.Status,desc);
				Assert.IsFalse(secretReadResult.IsEnteredOrNotTold,desc);
				Assert.AreEqual("",secretReadResult.PlainText,desc);
			}
			string fingerprint=VendorCredentials.GetFingerprint(programNum,0,"Key","Blank");
			Assert.AreNotEqual(fingerprint,VendorCredentials.GetFingerprint(programNum,0,"Blank","Blank"),"Not told is not empty.");
		}
		#endregion The link's other settings

		///<summary>The service says of a credential whether there is one (IsSet): that there is none is no secret. An earlier one says nothing, and then it is not known.</summary>
		[TestMethod]
		public void ACredentialThatIsNotEntered_IsKnownToBeEmpty() {
			foreach(bool? isSet in new bool?[] { false,true,null }) {
				JsonObject jsonObject=UntoldSettings.ToJson(new ProgramProperty { ProgramPropertyNum=1,ProgramNum=2,PropertyDesc="API Key",PropertyValue="",ComputerName="",IsMasked=true,IsHighSecurity=true });
				jsonObject.Remove("PropertyValue");
				if(isSet!=null) {
					jsonObject["IsSet"]=isSet.Value;
				}
				ProgramProperty programProperty=UntoldSettings.FromJson(jsonObject);
				Assert.AreEqual(isSet==false,programProperty.IsValueTold());
				Assert.AreEqual(isSet==false ? "" : null,ProgramProperties.GetPropValOrNotTold(new List<ProgramProperty> { programProperty },"API Key",0));
			}
		}

		#region The bridges
		[TestMethod]
		public void GlobalPayments_PayConnect_PaySimple_AndEdgeExpress_AreOffered_AndTheCallSaysWhatIsMissing() {
			AddLink(ProgramName.MeetInTheCloud,new[] { (GlobalPaymentsV2.PropAppId,"app"),(GlobalPaymentsV2.PropAccountName,"account") },GlobalPaymentsV2.PropAppKey);
			Assert.IsTrue(GlobalPaymentsV2.IsConfigured(0));
			Assert.IsTrue(GlobalPaymentsV2.ShowButton(0,null));
			Assert.AreEqual("account",GlobalPaymentsV2.GetConfig(0).AccountName);
			AssertLoud(GlobalPaymentsV2.PropAppKey,() => GlobalPaymentsV2.GetConfig(0).AppKey);
			Assert.IsTrue(GlobalPaymentsV2.GetConfig(0).IsKeyNotTold,"Test in the setup window says so, or the server tests.");
			Assert.IsFalse(new GlobalPaymentsV2Config { AppId="app",AppKey="typed" }.IsKeyNotTold);
			AddLink(ProgramName.PayConnect,new[] { ("Program Version","2") },PayConnect.ProgramProperties.ApiKey,PayConnect.ProgramProperties.ApiSecret);
			Assert.IsTrue(PayConnect2.HasCredentials(0));
			AssertLoud(PayConnect.ProgramProperties.ApiSecret,() => PayConnect2.GetCredentials(0));
			AddLink(ProgramName.PaySimple,new[] { (PaySimple.PropertyDescs.PaySimpleApiUserName,"user") },PaySimple.PropertyDescs.PaySimpleApiKey);
			Assert.IsTrue(PaySimple.HasCredentials(0));
			Assert.AreEqual("user",PaySimple.GetCredentials(0).ApiUserName);
			AssertLoud(PaySimple.PropertyDescs.PaySimpleApiKey,() => PaySimple.GetCredentials(0).ApiKey);
			AddLink(ProgramName.EdgeExpress,new[] { (ProgramProperties.PropertyDescs.EdgeExpress.XWebID,"123456789012"),(ProgramProperties.PropertyDescs.EdgeExpress.TerminalID,"12345678"),
				(ProgramProperties.PropertyDescs.EdgeExpress.PaymentType,"44") },ProgramProperties.PropertyDescs.EdgeExpress.AuthKey);
			Assert.IsTrue(PaymentWindowRules.ShowEdgeExpress(0));
			AssertLoud(ProgramProperties.PropertyDescs.EdgeExpress.AuthKey,() => { ProgramProperties.GetXWebCreds(0,out _); return null; });
		}

		///<summary>A credential that was not told says nothing of the settings that are: a link without them is not set up, as before.</summary>
		[TestMethod]
		public void WithoutTheOtherSettings_ALinkIsNotSetUp_AsBefore() {
			AddLink(ProgramName.MeetInTheCloud,new[] { (GlobalPaymentsV2.PropAppId,"") },GlobalPaymentsV2.PropAppKey);
			Assert.IsFalse(GlobalPaymentsV2.IsConfigured(0));
			AddLink(ProgramName.EdgeExpress,new[] { (ProgramProperties.PropertyDescs.EdgeExpress.XWebID,"12"),(ProgramProperties.PropertyDescs.EdgeExpress.TerminalID,"12345678"),
				(ProgramProperties.PropertyDescs.EdgeExpress.PaymentType,"44") },ProgramProperties.PropertyDescs.EdgeExpress.AuthKey);
			Assert.IsFalse(PaymentWindowRules.ShowEdgeExpress(0));
			AddLink(ProgramName.USPSAddresses,new[] { (UspsAddresses.PropConsumerKey,"") },UspsAddresses.PropConsumerSecret);
			Assert.IsFalse(UspsAddresses.IsConfigured());
		}

		[TestMethod]
		public void QuickBooksOnline_Usps_Clerri_AndPostcards_SayWhatIsThere() {
			AddLink(ProgramName.QuickBooksOnline,new[] { (QboSettings.PropClientId,"client"),(QboSettings.PropCompanyName,"Example company") },QboSettings.PropClientSecret,QboSettings.PropRealmId,
				QboSettings.PropRefreshToken);
			QboSettings qboSettings=QboSettings.Load();
			Assert.IsTrue(qboSettings.IsConnected);
			Assert.AreEqual("Example company",qboSettings.CompanyName);
			Assert.IsFalse(qboSettings.HasUnreadableLegacyValues);
			AssertLoud(QboSettings.PropClientSecret,() => qboSettings.ClientSecret);
			AssertLoud(QboSettings.PropRealmId,() => qboSettings.RealmId);
			AddLink(ProgramName.USPSAddresses,new[] { (UspsAddresses.PropConsumerKey,"consumer") },UspsAddresses.PropConsumerSecret);
			Assert.IsTrue(UspsAddresses.IsConfigured());
			AssertLoud(UspsAddresses.PropConsumerSecret,() => UspsAddresses.GetConfig().ConsumerSecret);
			long programNum=AddLink(ProgramName.Clerri,new[] { (ClerriProgram.PropDashboardAddress,"https://clerri.example.com/start") },ClerriProgram.PropClientKey);
			Assert.IsTrue(ClerriProgram.HasAnyClientKey(programNum));
			Assert.AreEqual("https://clerri.example.com/start",ClerriProgram.GetDashboardUrl(programNum,0,1,out _),"An address without the key does not ask for it.");
			AddLink(ProgramName.PostcardMania,new[] { (PostcardManiaProgram.PropertyDescs.ApiKey,"key") },PostcardManiaProgram.PropertyDescs.ApiSecret);
			Assert.IsTrue(PostcardManiaProgram.IsAnyAccountConfigured());
			AssertLoud(PostcardManiaProgram.PropertyDescs.ApiSecret,() => PostcardManiaProgram.GetAccount(0).ApiSecret);
			Assert.IsFalse(PostcardManiaProgram.GetAccount(0).IsKeyNotTold);
			_listPrograms.RemoveAll(x => x.ProgName==ProgramName.PostcardMania.ToString());
			_listProperties.RemoveAll(x => x.PropertyDesc==PostcardManiaProgram.PropertyDescs.ApiKey || x.PropertyDesc==PostcardManiaProgram.PropertyDescs.ApiSecret);//the next one gets the same number
			AddLink(ProgramName.PostcardMania,new[] { (PostcardManiaProgram.PropertyDescs.Environment,PostcardManiaProgram.EnvironmentProduction) },PostcardManiaProgram.PropertyDescs.ApiKey,
				PostcardManiaProgram.PropertyDescs.ApiSecret);
			PostcardManiaAccount account=PostcardManiaProgram.GetAccount(0);
			Assert.IsTrue(account.IsConfigured && account.IsKeyNotTold && !account.IsSandbox && PostcardManiaProgram.IsAnyAccountConfigured(),"The key may be left out as the secret is.");
			AssertLoud(PostcardManiaProgram.PropertyDescs.ApiKey,() => account.ApiKey);
			Assert.AreEqual(account.GetIdentity(),PostcardManiaProgram.GetAccount(0).GetIdentity());
			PostcardManiaAccount accountTyped=new PostcardManiaAccount { ApiSecret="another" };
			accountTyped.TakeKey(account);
			Assert.IsTrue(accountTyped.IsConfigured);
			Assert.AreNotEqual(account.GetIdentity(),accountTyped.GetIdentity());
		}

		[TestMethod]
		public void Prescribing_AndTheMonitoringProgram_SayWhatIsThere() {
			AddLink(ProgramName.eRx,new[] { (NewCropConfig.PropPartnerName,"partner"),(NewCropConfig.PropAccountName,"account"),(NewCropConfig.PropAccountId,"1"),(Erx.PropertyDescs.ClinicID,"7") },
				NewCropConfig.PropPassword,DoseSpotConfig.PropSubscriptionKey,Erx.PropertyDescs.ClinicKey);
			NewCropConfig newCropConfig=NewCropConfig.Load();
			CollectionAssert.AreEqual(new string[0],newCropConfig.GetMissingItems());
			AssertLoud(NewCropConfig.PropPassword,() => newCropConfig.Password);
			CollectionAssert.AreEqual(new string[0],DoseSpotConfig.GetMissingClinicItems(0));
			AssertLoud(DoseSpotConfig.PropSubscriptionKey,() => DoseSpotConfig.ReadSubscriptionKey().PlainText);
			AddLink(ProgramName.PDMP,new[] { (PdmpProperty.BambooUserName,"user"),(PdmpProperty.BambooFacilityNpi,"npi") },PdmpProperty.BambooPassword,PdmpProperty.BambooAuthToken,
				PdmpProperty.BambooAuthPassword);
			PdmpProperty pdmpProperty=PdmpProperty.LoadBambooForSetup(Programs.GetCur(ProgramName.PDMP),0);
			Assert.AreEqual("user",pdmpProperty.Username);
			Assert.IsTrue(pdmpProperty.HasPassword);
			Assert.IsTrue(pdmpProperty.HasBambooClientKey);
			StringAssert.StartsWith(PdmpProperty.GetCertificateStatusText(pdmpProperty,DateTime.UtcNow),"A client certificate is saved.");
			AssertLoud(PdmpProperty.BambooPassword,() => pdmpProperty.Password);
		}

		///<summary>The Auth Key of X-Charge: opening and saving its setup leaves one that was not told as it is, and encrypts one that was typed.</summary>
		[TestMethod]
		public void XChargesAuthKey_NotTold_IsLeftAlone() {
			List<ProgramProperty> listProperties=new List<ProgramProperty> { UntoldSettings.Make(1,2,"AuthKey",0),UntoldSettings.Make(2,2,"AuthKey",5) };
			listProperties[1].SetValueTyped("epsilon");
			ProgramProperties.DecryptXChargeAuthKeys(listProperties);
			Assert.IsTrue(ProgramProperties.TryEncryptXChargeAuthKeys(listProperties));
			Assert.IsFalse(listProperties[0].IsValueTold());
			Assert.AreEqual("epsilon",SecretValue.ReadOrBlank(listProperties[1].PropertyValue,LegacyPolicy.RejectPlaintext));
		}

		///<summary>The API's own copy of the processors' credentials: one that was not told is not known, so nothing is sent of it, and above all it is not cleared there.</summary>
		[TestMethod]
		public void TheProcessorsCredentials_NotTold_AreNotSentAsEmpty() {
			ProgramProperty programProperty=UntoldSettings.Make(1,2,PayConnect.ProgramProperties.ApiSecret,0);
			Dictionary<(long clinicNum,string name),string?> dictNotTold=BillingCredentials.Read(ProgramName.PayConnect,new[] { programProperty });
			Assert.IsNull(dictNotTold.Values.Single());
			Assert.AreEqual(0,BillingCredentials.GetChanges(dictNotTold,dictNotTold).Count);
			programProperty.SetValueTyped("");
			Dictionary<(long clinicNum,string name),string?> dictEmptied=BillingCredentials.Read(ProgramName.PayConnect,new[] { programProperty });
			Assert.AreEqual(0,BillingCredentials.GetChanges(dictNotTold,dictEmptied).Count);
			Assert.AreEqual(1,BillingCredentials.GetNotKnown(dictNotTold,dictEmptied).Count,"The window says so.");
			programProperty.SetValueTyped("epsilon");
			Assert.AreEqual("epsilon",BillingCredentials.Read(ProgramName.PayConnect,new[] { programProperty }).Values.Single());
		}
		#endregion The bridges
	}
}
