// MA-ROUTE-SECURITY (docs/port-notes/MA-ROUTE-SECURITY.md): the windows of providers, clinics, their preferences and replication servers with the area switched on: one request for a save, no row
// of their tables written by the program, no line of the program's own beside the API's, and the window open after a refusal. On this run's scratch database (ScratchDb); the OpenPMS API's
// answers are made here. Made-up providers and clinics only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using System.Windows.Forms;
using DataConnectionBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SecurityArea;
using UnitTestsCore;

namespace ODOPTSTests {
	[TestClass]
	public class SecurityRoutedSetupTests {
		private const string TABLES="provider,providerclinic,providercliniclink,providerident,clinic,clinicpref,replicationserver,sshhostkey,userod,usergroupattach";
		private readonly List<(string operationId,JsonObject? body)> _listCalls=new List<(string,JsonObject?)>();
		private ApiException? _refusal;
		///<summary>What the API stores of a save, so that a list read again has it.</summary>
		private Action<string,JsonObject>? _actionStore;
		private long _securityLogNum;

		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Security.CurUser=AccessRig.NewUser("Synthetic-9",null,AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.Setup,EnumPermType.ProviderEdit,EnumPermType.ProviderAdd,
				EnumPermType.ProviderAlphabetize,EnumPermType.ClinicEdit,EnumPermType.ReplicationSetup,EnumPermType.AdminDentalStudents));
			UserSettings.ActionScheduleOverride=x => { };
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			SecurityCalls.FuncAnswerOverride=null;
			UserSettings.EndSignIn();
			UserSettings.ActionScheduleOverride=null;
		}

		///<summary>From here on the area is the API's.</summary>
		private void SwitchOn() {
			_securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Security;
			SecurityCalls.FuncAnswerOverride=Answer;
		}

		private object? Answer(ApiCall apiCall) {
			if(apiCall.Operation.Method=="GET") {
				switch(apiCall.Operation.OperationId) {
					case "getProviderWhole":
						return MakeProviderWhole(apiCall.PathValues!["ProvNum"]);
					case "getClinicWhole":
						return MakeClinicWhole(apiCall.PathValues!["ClinicNum"]);
					case "getReplicationServer":
						return ApiRowValues.ToJson(ApiRowTables.Get<ReplicationServer>(),ReplicationServers.GetFirstOrDefault(x => x.ReplicationServerNum==apiCall.PathValues!["ReplicationServerNum"]));
					default:
						return null;
				}
			}
			_listCalls.Add((apiCall.Operation.OperationId,(apiCall.Body as JsonObject)?.DeepClone().AsObject()));
			if(_refusal!=null) {
				throw _refusal;
			}
			_actionStore?.Invoke(apiCall.Operation.OperationId,(apiCall.Body as JsonObject)!);
			switch(apiCall.Operation.OperationId) {
				case "saveProvider":
					return new ProviderSaved { ProvNum=(apiCall.Body as JsonObject)!["ProvNum"]?.GetValue<long>()??987654 };
				case "saveClinic":
					return new SaveClinicResponse { ClinicNum=(apiCall.Body as JsonObject)!["ClinicNum"]?.GetValue<long>()??987655 };
				case "setClinicPrefs":
					return new ClinicPrefsSaved();
				case "createReplicationServer":
					return new ApiReplicationServer { ReplicationServerNum=987656 };
				default:
					return null;
			}
		}

		private static JsonObject ToNumbers(ProviderClinic? providerClinic) {
			return new JsonObject { ["StateLicense"]=providerClinic?.StateLicense??"",["DEANum"]=providerClinic?.DEANum??"",["StateRxID"]=providerClinic?.StateRxID??"",
				["StateWhereLicensed"]=providerClinic?.StateWhereLicensed??"",["CareCreditMerchantId"]=providerClinic?.CareCreditMerchantId??"" };
		}

		private static JsonObject MakeProviderWhole(long provNum) {
			List<long> listClinicNums=DataCore.GetTable("SELECT ClinicNum FROM providercliniclink WHERE ProvNum="+POut.Long(provNum)).Select().Select(x => PIn.Long(x[0].ToString()!)).ToList();
			Userod? userod=Userods.GetFirstOrDefault(x => x.ProvNum==provNum);
			return new JsonObject { ["Provider"]=ApiRowValues.ToJson(ApiRowTables.Get<Provider>(),Providers.GetProvFromDb(provNum)),
				["Defaults"]=ToNumbers(ProviderClinics.GetOne(provNum,0)),["ProviderClinics"]=new JsonArray(),["IsAllClinics"]=listClinicNums.Count==0,["IsNoClinic"]=listClinicNums.Contains(-1),
				["ClinicNums"]=new JsonArray(listClinicNums.Where(x => x>0).Select(x => (JsonNode?)x).ToArray()),["Idents"]=new JsonArray(),
				["User"]=userod==null ? null : new JsonObject { ["UserNum"]=userod.UserNum,["UserName"]=userod.UserName } };
		}

		private static JsonObject MakeClinicWhole(long clinicNum) {
			string billingType=DataCore.GetScalar("SELECT ValueString FROM clinicpref WHERE PrefName='PracticeDefaultBillType' AND ClinicNum="+POut.Long(clinicNum));
			return new JsonObject { ["Clinic"]=ApiRowValues.ToJson(ApiRowTables.Get<Clinic>(),Clinics.GetClinicNoCache(clinicNum)),["MedLabAccountNum"]=null,["SpecialtyDefNums"]=new JsonArray(),
				["DefaultBillingType"]=string.IsNullOrEmpty(billingType) ? (JsonNode?)null : PIn.Long(billingType),["IsBenefitToPatient"]=false,["AutoReceiveNoAssign"]=null };
		}

		private static string GetTables() {
			return string.Join(";",DataCore.GetTable("CHECKSUM TABLE "+TABLES).Select().Select(x => x[0]+"="+x[1]));
		}

		private static ApiException MakeRefusal(string words) {
			ApiException apiException=new ApiException("saveProvider",409,"in_use","","Refused.");
			typeof(ApiException).GetProperty(nameof(ApiException.UserDetail))!.SetValue(apiException,words);
			return apiException;
		}

		private void AssertNoLines() {
			foreach(EnumPermType permType in new[] { EnumPermType.ProviderAdd,EnumPermType.ProviderEdit,EnumPermType.ClinicEdit,EnumPermType.ReplicationSetup,EnumPermType.SecurityAdmin }) {
				CollectionAssert.AreEqual(new string[0],AccessRig.LogTexts(_securityLogNum,permType),"The API writes the lines of what it saves: "+permType);
			}
		}

		private static void SetText(object form,string name,string text) {
			AccessRig.Get<Control>(form,name).Text=text;
		}

		#region Providers
		[TestMethod]
		public void EditProvider_IsOneRequest_AndWritesNothingItself() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			Clinics.RefreshCache();
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("P"),"Pat","Example",FeeScheds.GetFirst(true).FeeSchedNum);
			Providers.RefreshCache();
			SwitchOn();
			string tables=GetTables();
			Provider provider=Providers.GetProv(provNum);
			AccessRig.Run(() => {
				using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=provider };
				AccessRig.Call(formProvEdit,"FormProvEdit_Load");
				SetText(formProvEdit,"textSuffix","DDS");
				SetText(formProvEdit,"textDEANum","DEA-1");
				AccessRig.Get<List<ProviderIdent>>(formProvEdit,"_listProviderIdents").Add(new ProviderIdent { ProvNum=provNum,PayorID="P1",IDNumber="7" });
				AccessRig.Get<OpenPmsDental.UI.CheckBox>(formProvEdit,"checkAllClinics").Checked=false;
				OpenPmsDental.UI.ListBox listBoxClinics=AccessRig.Get<OpenPmsDental.UI.ListBox>(formProvEdit,"listBoxClinics");
				listBoxClinics.SetSelected(listBoxClinics.Items.GetAll<Clinic>().FindIndex(x => x.ClinicNum==clinicNum));
				_refusal=MakeRefusal("Not now.");
				AccessRig.Call(formProvEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.None,formProvEdit.DialogResult);
				Assert.AreNotEqual("DDS",provider.Suffix,"What the list has stays as it is stored.");
				_refusal=null;
				AccessRig.Call(formProvEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formProvEdit.DialogResult);
				Assert.IsTrue(formProvEdit.IsSavedByApi);
				AccessRig.Call(formProvEdit,"FormProvEdit_Closing",null,new CancelEventArgs());
			});
			Assert.AreEqual(tables,GetTables());
			Assert.AreEqual(2,_listCalls.Count);
			JsonObject jsonObject=_listCalls[1].body!;
			Assert.AreEqual("DDS",jsonObject["Provider"]!["Suffix"]!.GetValue<string>());
			Assert.AreEqual("DEA-1",jsonObject["Defaults"]!["DEANum"]!.GetValue<string>());
			Assert.AreEqual("[{\"PayorID\":\"P1\",\"SuppIDType\":\"BlueCross\",\"IDNumber\":\"7\"}]",jsonObject["Idents"]!.ToJsonString());
			Assert.AreEqual("["+clinicNum+"]",jsonObject["ClinicNums"]!.ToJsonString());
			Assert.IsFalse(jsonObject.ContainsKey("User"));
			AssertNoLines();
		}

		///<summary>One of its questions gets no answer as it opens. Left open, Save stored what the boxes that were never filled say.</summary>
		[TestMethod]
		public void EditProvider_ThatCannotBeRead_SaysSo_AndCloses_AndSavesNothing() {
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("P"),"Pat","Example",FeeScheds.GetFirst(true).FeeSchedNum);
			Providers.RefreshCache();
			SwitchOn();
			string tables=GetTables();
			List<string> listShown=new List<string>();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Clinical;
			ApiRows.FuncGetSessionOverride=() => throw new ApiException("listEhrProvKeys",503,"unavailable","","The database cannot be reached");
			SetupListsL.ActionShowOverride=listShown.Add;
			try {
				AccessRig.Run(() => {
					using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=Providers.GetProv(provNum) };
					AccessRig.Call(formProvEdit,"FormProvEdit_Load");
					Assert.AreEqual(DialogResult.Cancel,formProvEdit.DialogResult);
					AccessRig.Call(formProvEdit,"FormProvEdit_Closing",null,new CancelEventArgs());
				});
			}
			finally {
				SetupListsL.ActionShowOverride=null;
				ApiRows.FuncGetSessionOverride=null;
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			Assert.AreEqual("This could not be read. Please try again.",string.Join(" | ",listShown));
			Assert.AreEqual(0,_listCalls.Count);
			Assert.AreEqual(tables,GetTables());
		}

		[TestMethod]
		public void ANewProvider_Cancelled_WritesNothing_AndHidingOneSendsTheAnswers() {
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("P"),"Pat","Example",FeeScheds.GetFirst(true).FeeSchedNum);
			Providers.RefreshCache();
			SwitchOn();
			string tables=GetTables();
			AccessRig.Run(() => {
				using(FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=new Provider { IsNew=true },IsNew=true }) {
					AccessRig.Call(formProvEdit,"FormProvEdit_Load");
					AccessRig.Call(formProvEdit,"FormProvEdit_Closing",null,new CancelEventArgs());
				}
				using(FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=Providers.GetProv(provNum) }) {
					AccessRig.Call(formProvEdit,"FormProvEdit_Load");
					AccessRig.Get<OpenPmsDental.UI.CheckBox>(formProvEdit,"checkIsHidden").Checked=true;
					AccessRig.Call(formProvEdit,"butSave_Click");
				}
			});
			Assert.AreEqual(tables,GetTables());
			CollectionAssert.Contains(_listCalls.Single().body!["Confirm"]!.AsArray().Select(x => x!.GetValue<string>()).ToList(),ProviderEdit.REASON_SCHEDULE);
		}

		///<summary>The program's own save, with the area off: without a fee schedule Database Maintenance names the student.</summary>
		[TestMethod]
		public void ANewStudent_GetsTheFirstFeeScheduleAndSpecialty() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"),(PrefName.SecurityGroupForStudents,AccessRig.NewGroup().ToString()));
			SchoolClasses.Insert(new SchoolClass { GradYear=2035,Descript="Synthetic" });
			SchoolClasses.RefreshCache();
			FeeScheds.Insert(new FeeSched { Description=AccessRig.NewName("Fees "),FeeSchedType=FeeScheduleType.Normal });
			FeeScheds.RefreshCache();
			long provNum=0;
			AccessRig.Run(() => {
				using FormProvStudentEdit formProvStudentEdit=new FormProvStudentEdit { ProviderStudent=new Provider { IsNew=true } };
				AccessRig.Call(formProvStudentEdit,"FormProvStudentEdit_Load");
				SetText(formProvStudentEdit,"textFirstName","Ann");
				SetText(formProvStudentEdit,"textLastName","Example");
				SetText(formProvStudentEdit,"textAbbr","ExamA");
				SetText(formProvStudentEdit,"textUserName",AccessRig.NewName("ann."));
				AccessRig.Call(formProvStudentEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formProvStudentEdit.DialogResult);
				provNum=formProvStudentEdit.ProviderStudent.ProvNum;
			},actionWindow:form => { });
			Provider provider=Providers.GetProvFromDb(provNum);
			Assert.AreEqual(FeeScheds.GetFirst(true).FeeSchedNum,provider.FeeSched);
			Assert.AreEqual(Defs.GetDefsForCategory(DefCat.ProviderSpecialties,true).First().DefNum,provider.Specialty);
		}

		[TestMethod]
		public void ANewStudent_GetsTheStartPassword_ThatIsShown() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"));
			SchoolClasses.Insert(new SchoolClass { GradYear=2034,Descript="Synthetic" });
			SchoolClasses.RefreshCache();
			SwitchOn();
			string tables=GetTables();
			List<string> listShown=new List<string>();
			AccessRig.Run(() => {
				using FormProvStudentEdit formProvStudentEdit=new FormProvStudentEdit { ProviderStudent=new Provider { IsNew=true } };
				AccessRig.Call(formProvStudentEdit,"FormProvStudentEdit_Load");
				SetText(formProvStudentEdit,"textFirstName","Sue");
				SetText(formProvStudentEdit,"textLastName","Example");
				SetText(formProvStudentEdit,"textAbbr","ExamS");
				SetText(formProvStudentEdit,"textUserName","sue.example");
				_refusal=MakeRefusal("Not now.");
				AccessRig.Call(formProvStudentEdit,"butSave_Click");
				_refusal=null;
				AccessRig.Call(formProvStudentEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formProvStudentEdit.DialogResult);
				Assert.AreEqual(987654,formProvStudentEdit.ProviderStudent.ProvNum);
			},actionWindow:form => listShown.Add(AccessRig.Get<Control>(form,"textMain").Text));
			Assert.AreEqual(tables,GetTables());
			Assert.AreEqual(2,_listCalls.Count);
			JsonObject jsonObjectUser=_listCalls[1].body!["User"]!.AsObject();
			Assert.AreEqual(_listCalls[0].body!["User"]!.ToJsonString(),jsonObjectUser.ToJsonString(),"Save again is the same request.");
			string password=listShown.Single().Split("sue.example: ")[1].Trim();
			Assert.IsTrue(Authentication.CheckPassword(new Userod { Password=jsonObjectUser["PasswordHash"]!.GetValue<string>() },password));
			Assert.IsTrue(jsonObjectUser["IsPasswordResetRequired"]!.GetValue<bool>());
			AssertNoLines();
		}

		///<summary>No answer came: Save again is the same request, a typed password too, and another password is another one.</summary>
		[TestMethod]
		public void ATypedPassword_SavedAgain_IsTheSameRequest() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"));
			SchoolClasses.Insert(new SchoolClass { GradYear=2036,Descript="Synthetic" });
			SchoolClasses.RefreshCache();
			SwitchOn();
			void SaveTwice(Form form) {
				_listCalls.Clear();
				SetText(form,"textAbbr",AccessRig.NewName("A"));
				SetText(form,"textUserName","kim.example");
				foreach(string password in new[] { "Synthetic-1","Synthetic-1","Synthetic-2" }) {
					SetText(form,"textPassword",password);
					_refusal=MakeRefusal("Not now.");
					AccessRig.Call(form,"butSave_Click");
				}
				string[] arrayUsers=_listCalls.Select(x => x.body!["User"]!.ToJsonString()).ToArray();
				Assert.AreEqual(3,arrayUsers.Length);
				Assert.AreEqual(arrayUsers[0],arrayUsers[1]);
				Assert.AreNotEqual(arrayUsers[0],arrayUsers[2]);
			}
			AccessRig.Run(() => {
				using FormProvStudentEdit formProvStudentEdit=new FormProvStudentEdit { ProviderStudent=new Provider { IsNew=true } };
				AccessRig.Call(formProvStudentEdit,"FormProvStudentEdit_Load");
				SetText(formProvStudentEdit,"textFirstName","Kim");
				SetText(formProvStudentEdit,"textLastName","Example");
				SaveTwice(formProvStudentEdit);
				using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=new Provider { IsNew=true,IsInstructor=true },IsNew=true };
				AccessRig.Call(formProvEdit,"FormProvEdit_Load");
				SetText(formProvEdit,"textFName","Kim");
				SetText(formProvEdit,"textLName","Example");
				SaveTwice(formProvEdit);
			});
		}

		///<summary>Two users can have the same provider. Only one's own password goes in a session opened again for it.</summary>
		[TestMethod]
		public void AnInstructorsPassword_IsOnesOwn_ByTheUser() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyHideDentalSchools,"0"));
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("I"),"Ina","Example",FeeScheds.GetFirst(true).FeeSchedNum);
			DataCore.NonQ("UPDATE provider SET IsInstructor=1 WHERE ProvNum="+POut.Long(provNum));
			Providers.RefreshCache();
			long userGroupNum=AccessRig.NewGroup(EnumPermType.SecurityAdmin,EnumPermType.ProviderEdit,EnumPermType.AdminDentalInstructors);
			AccessRig.NewUser("Synthetic-9",x => x.ProvNum=provNum,userGroupNum);
			AccessRig.NewUser("Synthetic-9",x => x.ProvNum=provNum,userGroupNum);
			Userod userodShown=Providers.GetAttachedUsers(provNum)[0];//the one whose name the window shows
			Userod userodOther=Providers.GetAttachedUsers(provNum)[1];
			SwitchOn();
			int countOpened=0;
			PasswordSaves.FuncOpenAgainOverride=x => {
				countOpened++;
				return null!;
			};
			SecurityL.FuncPresentPasswordOverride=() => "Synthetic-9";
			try {
				foreach(Userod userod in new[] { userodOther,userodShown }) {
					Security.CurUser=userod.Copy();
					AccessRig.Run(() => {
						using FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=Providers.GetProvFromDb(provNum) };
						AccessRig.Call(formProvEdit,"FormProvEdit_Load");
						SetText(formProvEdit,"textPassword","Synthetic-2");
						AccessRig.Call(formProvEdit,"butSave_Click");
						Assert.AreEqual(DialogResult.OK,formProvEdit.DialogResult);
					});
					Assert.AreEqual(userod==userodShown ? 1 : 0,countOpened);
				}
			}
			finally {
				PasswordSaves.FuncOpenAgainOverride=null;
				SecurityL.FuncPresentPasswordOverride=null;
			}
		}

		[TestMethod]
		public void TheOrderOfTheProviders_IsOneSave_AndARefusalKeepsTheStoredOne() {
			ProviderT.CreateProvider(AccessRig.NewName("P"),"Pat","Example");
			ProviderT.CreateProvider(AccessRig.NewName("Q"),"Quinn","Example");
			Providers.RefreshCache();
			SwitchOn();
			string tables=GetTables();
			AccessRig.Run(() => {
				using FormProviderSetup formProviderSetup=new FormProviderSetup();
				AccessRig.Call(formProviderSetup,"FormProviderSetup_Load");
				AccessRig.Call(formProviderSetup,"FillGrid",true);
				OpenPmsDental.UI.GridOD gridOD=AccessRig.Get<OpenPmsDental.UI.GridOD>(formProviderSetup,"gridMain");
				List<long> GetOrder() {
					return gridOD.ListGridRows.Select(x => ((Provider)x.Tag).ProvNum).ToList();
				}
				List<long> listProvNums=GetOrder();
				gridOD.SetAll(false);
				gridOD.SetSelected(1,true);
				_refusal=MakeRefusal("Somebody else changed the list.");
				AccessRig.Call(formProviderSetup,"butUp_Click");
				CollectionAssert.AreEqual(listProvNums,GetOrder());
				_refusal=null;
				gridOD.SetAll(false);
				gridOD.SetSelected(1,true);
				AccessRig.Call(formProviderSetup,"butUp_Click");
				Assert.AreEqual(listProvNums[1],GetOrder()[0]);
				AccessRig.Call(formProviderSetup,"butAlphabetize_Click");
			});
			Assert.AreEqual(tables,GetTables());
			CollectionAssert.AreEqual(new[] { "reorderProviders","reorderProviders","reorderProviders" },_listCalls.Select(x => x.operationId).ToList());
			Assert.AreEqual(PIn.Int(DataCore.GetScalar("SELECT COUNT(*) FROM provider")),_listCalls[1].body!["ProvNums"]!.AsArray().Count,"Every provider, hidden ones too.");
			Assert.AreEqual("{\"IsAlphabetized\":true}",_listCalls[2].body!.ToJsonString());
		}
		#endregion Providers

		#region Clinics
		[TestMethod]
		public void EditClinic_SavesItself_AndTheListOnlyTheOrder() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.ClinicListIsAlphabetical,"0"));
			ClinicT.CreateClinic(AccessRig.NewName("Clinic "));
			ClinicT.CreateClinic(AccessRig.NewName("Clinic "));
			int itemOrder=0;
			foreach(DataRow dataRow in DataCore.GetTable("SELECT ClinicNum FROM clinic ORDER BY ClinicNum").Rows) {//other tests' clinics have no place
				DataCore.NonQ("UPDATE clinic SET ItemOrder="+POut.Int(++itemOrder)+" WHERE ClinicNum="+dataRow["ClinicNum"]);
			}
			Clinics.RefreshCache();
			SwitchOn();
			string tables=GetTables();
			List<long> listClinicNums=new List<long>();
			AccessRig.Run(() => {
				using FormClinics formClinics=new FormClinics { DoIncludeHQInList=true,IsMultiSelect=true };
				AccessRig.Call(formClinics,"FormClinics_Load");
				listClinicNums=formClinics.ListClinics.Select(x => x.ClinicNum).Where(x => x>0).ToList();
				OpenPmsDental.UI.GridOD gridOD=AccessRig.Get<OpenPmsDental.UI.GridOD>(formClinics,"gridMain");
				AccessRig.Call(formClinics,"gridMain_CellDoubleClick",null,new OpenPmsDental.UI.ODGridClickEventArgs(0,1,MouseButtons.Left));
				AccessRig.Call(formClinics,"butAdd_Click");
				Assert.AreEqual(987655,formClinics.ListClinics.Last().ClinicNum);
				formClinics.ListClinics.RemoveAll(x => x.ClinicNum==987655);//no API stored it here
				gridOD.SetAll(false);
				gridOD.SetSelected(1,true);
				AccessRig.Call(formClinics,"butDown_Click");
				AccessRig.Call(formClinics,"FormClinics_Closing",null,new CancelEventArgs());
			},actionWindow:form => {
				SetText(form,"textDescription","Changed here");
				SetText(form,"textClinicAbbr",AccessRig.NewName("Abbr "));
				AccessRig.Get<OpenPmsDental.UI.CheckBox>(form,"checkAlwaysAssignBenToPatient").Checked=true;
				AccessRig.Call(form,"butSave_Click");
			});
			Assert.AreEqual(tables,GetTables());
			CollectionAssert.AreEqual(new[] { "saveClinic","saveClinic","reorderClinics" },_listCalls.Where(x => x.operationId.EndsWith("Clinic") || x.operationId.EndsWith("Clinics"))
				.Select(x => x.operationId).Where(x => x!="copyProgramPropertiesToClinics").ToList());
			Assert.AreEqual(listClinicNums[0],_listCalls[0].body!["ClinicNum"]!.GetValue<long>());
			Assert.AreEqual("Changed here",_listCalls[0].body!["Clinic"]!["Description"]!.GetValue<string>());
			Assert.IsTrue(_listCalls[0].body!["IsBenefitToPatient"]!.GetValue<bool>());
			Assert.IsNull(_listCalls[1].body!["ClinicNum"]);
			(listClinicNums[0],listClinicNums[1])=(listClinicNums[1],listClinicNums[0]);
			CollectionAssert.AreEqual(listClinicNums,_listCalls.Last().body!["ClinicNums"]!.AsArray().Select(x => x!.GetValue<long>()).ToList());
			AssertNoLines();
		}

		///<summary>A clinic's billing type that is hidden now stays, and can be changed.</summary>
		[TestMethod]
		public void EditClinic_AHiddenBillingType_Stays_UntilAnotherIsChosen() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			long defNumHidden=DefT.CreateDefinition(DefCat.BillingTypes,AccessRig.NewName("Hidden "),isHidden:true).DefNum;
			long defNumOther=DefT.CreateDefinition(DefCat.BillingTypes,AccessRig.NewName("Other ")).DefNum;
			ClinicPrefs.Insert(new ClinicPref { ClinicNum=clinicNum,PrefName=PrefName.PracticeDefaultBillType,ValueString=POut.Long(defNumHidden) });
			Defs.RefreshCache();
			Clinics.RefreshCache();
			ClinicPrefs.RefreshCache();
			SwitchOn();
			foreach((long? defNumChosen,string expected) in new[] { ((long?)null,""),(0L,"null"),(defNumOther,defNumOther.ToString()) }) {
				_listCalls.Clear();
				AccessRig.Run(() => {
					using FormClinicEdit formClinicEdit=new FormClinicEdit(Clinics.GetClinic(clinicNum).Copy());
					AccessRig.Call(formClinicEdit,"FormClinicEdit_Load");
					SetText(formClinicEdit,"textSchedRules","Changed "+expected);
					SetText(formClinicEdit,"textClinicAbbr",AccessRig.NewName("Abbr "));
					if(defNumChosen!=null) {
						AccessRig.Get<OpenPmsDental.UI.ComboBox>(formClinicEdit,"comboDefaultBillingType").SetSelectedDefNum(defNumChosen.Value);
					}
					AccessRig.Call(formClinicEdit,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formClinicEdit.DialogResult,expected);
				});
				JsonObject jsonObject=_listCalls.Single(x => x.operationId=="saveClinic").body!;
				Assert.AreEqual(expected,jsonObject.ContainsKey("DefaultBillingType") ? jsonObject["DefaultBillingType"]?.ToJsonString()??"null" : "");
			}
		}

		///<summary>Whether another clinic has the account at the medical laboratory is asked by the save (409 account_in_use): the list of clinics that comes through the API is without the accounts.</summary>
		[TestMethod]
		public void EditClinic_TheAccountAtTheLaboratory_IsCheckedByTheSave() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"));
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			long clinicNumOther=ClinicT.CreateClinic(AccessRig.NewName("Other ")).ClinicNum;
			DataCore.NonQ("UPDATE clinic SET MedLabAccountNum='SAMPLE1' WHERE ClinicNum="+POut.Long(clinicNumOther));
			long hL7DefNum=OpenPmsDentalBusiness.Crud.HL7DefCrud.Insert(new HL7Def { Description="Sample laboratory",IsEnabled=true,IsInternal=true,InternalType=HL7InternalType.MedLabv2_3 });
			HL7Defs.RefreshCache();
			Clinics.RefreshCache();
			SwitchOn();
			try {
				AccessRig.Run(() => {
					using FormClinicEdit formClinicEdit=new FormClinicEdit(Clinics.GetClinic(clinicNum).Copy());
					AccessRig.Call(formClinicEdit,"FormClinicEdit_Load");
					SetText(formClinicEdit,"textClinicAbbr",AccessRig.NewName("Abbr "));
					SetText(formClinicEdit,"textMedLabAcctNum","SAMPLE1");
					AccessRig.Call(formClinicEdit,"butSave_Click");
				});
				Assert.AreEqual("SAMPLE1",_listCalls.Single(x => x.operationId=="saveClinic").body!["MedLabAccountNum"]!.GetValue<string>());
			}
			finally {
				DataCore.NonQ("DELETE FROM hl7def WHERE HL7DefNum="+POut.Long(hL7DefNum));
				HL7Defs.RefreshCache();
			}
		}

		///<summary>What was saved is in this computer's lists afterwards, and the program sends no signal of its own.</summary>
		[TestMethod]
		public void AfterASave_TheListsAreReadAgain_WithoutASignal() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.SheetsDefaultRx,"0"));
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			long provNum=ProviderT.CreateProvider(AccessRig.NewName("P"),"Pat","Example",FeeScheds.GetFirst(true).FeeSchedNum);
			long sheetDefNum=SheetDefs.InsertOrUpdate(new SheetDef(SheetTypeEnum.Rx) { Description=AccessRig.NewName("Rx "),SheetFieldDefs=new List<SheetFieldDef>(),IsNew=true });
			SheetDefs.RefreshCache();
			Clinics.RefreshCache();
			Providers.RefreshCache();
			SwitchOn();
			_actionStore=(operationId,jsonObject) => {
				switch(operationId) {
					case "saveClinic":
						DataCore.NonQ("UPDATE clinic SET Description='"+POut.String(jsonObject["Clinic"]!["Description"]!.GetValue<string>())+"' WHERE ClinicNum="+POut.Long(clinicNum));
						return;
					case "saveProvider":
						DataCore.NonQ("UPDATE provider SET Suffix='"+POut.String(jsonObject["Provider"]!["Suffix"]!.GetValue<string>())+"' WHERE ProvNum="+POut.Long(provNum));
						return;
					case "setClinicPrefs":
						foreach(JsonNode? jsonNode in jsonObject["Items"]!.AsArray()) {
							string prefName=POut.String(jsonNode!["PrefName"]!.GetValue<string>());
							DataCore.NonQ("DELETE FROM clinicpref WHERE ClinicNum="+POut.Long(clinicNum)+" AND PrefName='"+prefName+"'");
							if(jsonNode["ValueString"]!=null) {
								DataCore.NonQ("INSERT INTO clinicpref (ClinicNum,PrefName,ValueString) VALUES ("+POut.Long(clinicNum)+",'"+prefName+"','"
									+POut.String(jsonNode["ValueString"]!.GetValue<string>())+"')");
							}
						}
						return;
				}
			};
			int countSignals=0;
			void Invalid(object? sender,ValidEventArgs e) {//as the main window
				countSignals+=e.IsSignalSent || e.ITypes.Contains(InvalidType.Prefs) ? 0 : 1;//the practice's preferences, in Sheet Defaults, are not of this area
				Cache.Refresh(e.ITypes);
			}
			DataValid.EventInvalid+=Invalid;
			try {
				AccessRig.Run(() => {
					using(FormClinicEdit formClinicEdit=new FormClinicEdit(Clinics.GetClinic(clinicNum).Copy())) {
						AccessRig.Call(formClinicEdit,"FormClinicEdit_Load");
						SetText(formClinicEdit,"textDescription","Changed here");
						SetText(formClinicEdit,"textClinicAbbr",AccessRig.NewName("Abbr "));
						AccessRig.Call(formClinicEdit,"butSave_Click");
					}
					using(FormProvEdit formProvEdit=new FormProvEdit { ProviderCur=Providers.GetProv(provNum) }) {
						AccessRig.Call(formProvEdit,"FormProvEdit_Load");
						SetText(formProvEdit,"textSuffix","DDS");
						AccessRig.Call(formProvEdit,"butSave_Click");
						AccessRig.Call(formProvEdit,"FormProvEdit_Closing",null,new CancelEventArgs());
					}
					using(FormSheetDefDefaults formSheetDefDefaults=new FormSheetDefDefaults()) {
						AccessRig.Get<OpenPmsDental.UI.ComboBoxClinicPicker>(formSheetDefDefaults,"comboClinicDefault").ClinicNumSelected=clinicNum;
						AccessRig.Call(formSheetDefDefaults,"FormSheetDefDefaults_Load");
						AccessRig.Get<OpenPmsDental.UI.ComboBox>(formSheetDefDefaults,"comboRx").SetSelectedKey<SheetDef>(sheetDefNum,x => x.SheetDefNum);
						AccessRig.Call(formSheetDefDefaults,"butSave_Click");
					}
				});
				Assert.AreEqual("Changed here",Clinics.GetClinic(clinicNum).Description);
				Assert.AreEqual("DDS",Providers.GetProv(provNum).Suffix);
				Assert.AreEqual(sheetDefNum,ClinicPrefs.GetLong(PrefName.SheetsDefaultRx,clinicNum));
				Assert.AreEqual(0,countSignals);
			}
			finally {
				DataValid.EventInvalid-=Invalid;
			}
			//These read their list again themselves (Billing Defaults, Billing Options).
			BillingDefaultsSettings billingDefaultsSettings=BillingDefaultsByClinic.GetSettings(clinicNum);
			billingDefaultsSettings.UsePracticeDefaults=false;
			billingDefaultsSettings.EmailBody="Other text";
			Assert.IsTrue(BillingDefaultsByClinic.SaveSettings(billingDefaultsSettings,BillingDefaultsByClinic.GetSettings(clinicNum)));
			Assert.AreEqual("Other text",BillingDefaultsByClinic.GetSettings(clinicNum).EmailBody);
			Assert.IsTrue(BillingOptionsClinicDefaults.SaveForClinic(clinicNum,new List<KeyValuePair<PrefName,string>> { new KeyValuePair<PrefName,string>(PrefName.BillingAgeOfAccount,"60") },
				new List<ClinicPref>()));
			Assert.AreEqual("60",ClinicPrefs.GetWhere(x => x.ClinicNum==clinicNum && x.PrefName==PrefName.BillingAgeOfAccount).Single().ValueString);
		}

		[TestMethod]
		public void SheetDefaults_OfAClinic_AreOneSave() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.SheetsDefaultRx,"0"));
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			Clinics.RefreshCache();
			long sheetDefNum=SheetDefs.InsertOrUpdate(new SheetDef(SheetTypeEnum.Rx) { Description=AccessRig.NewName("Rx "),SheetFieldDefs=new List<SheetFieldDef>(),IsNew=true });
			SheetDefs.RefreshCache();
			SwitchOn();
			string tables=GetTables();
			AccessRig.Run(() => {
				using FormSheetDefDefaults formSheetDefDefaults=new FormSheetDefDefaults();
				AccessRig.Get<OpenPmsDental.UI.ComboBoxClinicPicker>(formSheetDefDefaults,"comboClinicDefault").ClinicNumSelected=clinicNum;
				AccessRig.Call(formSheetDefDefaults,"FormSheetDefDefaults_Load");
				AccessRig.Get<OpenPmsDental.UI.ComboBox>(formSheetDefDefaults,"comboRx").SetSelectedKey<SheetDef>(sheetDefNum,x => x.SheetDefNum);
				AccessRig.Call(formSheetDefDefaults,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formSheetDefDefaults.DialogResult);
			});
			Assert.AreEqual(tables,GetTables());
			Assert.AreEqual("{\"ClinicNum\":"+clinicNum+",\"Items\":[{\"PrefName\":\"SheetsDefaultRx\",\"ValueString\":\""+sheetDefNum+"\",\"ValueOld\":null}]}",_listCalls.Single().body!.ToJsonString());
		}

		///<summary>With the preferences and the clinic's own values both saved through the API, Save reads the lists once: it read them again for every box.</summary>
		[TestMethod]
		public void SheetDefaults_Save_ReadsTheListsOnce() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.SheetsDefaultRx,"0"),(PrefName.LabelPatientDefaultSheetDefNum,"0"));
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			Clinics.RefreshCache();
			long NewSheetDef(SheetTypeEnum sheetType) => SheetDefs.InsertOrUpdate(new SheetDef(sheetType) { Description=AccessRig.NewName("Sheet "),SheetFieldDefs=new List<SheetFieldDef>(),IsNew=true });
			long sheetDefNumRx=NewSheetDef(SheetTypeEnum.Rx);
			long sheetDefNumLabel=NewSheetDef(SheetTypeEnum.LabelPatient);
			SheetDefs.RefreshCache();
			SwitchOn();
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Security || x==ApiArea.Preferences;
			List<JsonObject> listBodies=new List<JsonObject>();
			OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.FuncAnswerOverride=x => {
				listBodies.Add(x);
				return new PreferencesSaved { Changed=new List<PreferencesSavedChangedItem>() };
			};
			OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.ActionReadAgainOverride=() => { };
			List<string> listInvalid=new List<string>();
			void Invalid(object? sender,ValidEventArgs e) {
				listInvalid.Add(string.Join(",",e.ITypes)+" "+e.IsSignalSent);
			}
			DataValid.EventInvalid+=Invalid;
			try {
				AccessRig.Run(() => {
					using FormSheetDefDefaults formSheetDefDefaults=new FormSheetDefDefaults();
					AccessRig.Get<OpenPmsDental.UI.ComboBoxClinicPicker>(formSheetDefDefaults,"comboClinicDefault").ClinicNumSelected=clinicNum;
					AccessRig.Call(formSheetDefDefaults,"FormSheetDefDefaults_Load");
					AccessRig.Get<OpenPmsDental.UI.ComboBox>(formSheetDefDefaults,"comboRx").SetSelectedKey<SheetDef>(sheetDefNumRx,x => x.SheetDefNum);
					AccessRig.Get<OpenPmsDental.UI.ComboBox>(formSheetDefDefaults,"comboLabel").SetSelectedKey<SheetDef>(sheetDefNumLabel,x => x.SheetDefNum);
					AccessRig.Call(formSheetDefDefaults,"butSave_Click");
					Assert.AreEqual(DialogResult.OK,formSheetDefDefaults.DialogResult);
				});
			}
			finally {
				DataValid.EventInvalid-=Invalid;
				OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.FuncAnswerOverride=null;
				OpenPmsDentalBusiness.Api.PreferencesArea.PreferenceSave.ActionReadAgainOverride=null;
			}
			Assert.AreEqual("Prefs,ClinicPrefs True",string.Join("|",listInvalid));
			StringAssert.Contains(listBodies.Single().ToJsonString(),"\"PrefName\":\"LabelPatientDefaultSheetDefNum\",\"ValueString\":\""+sheetDefNumLabel+"\"");
			Assert.AreEqual("setClinicPrefs",_listCalls.Single().operationId);
		}

		///<summary>Another clinic picked while the API refuses: said in the window's words, and the clinic whose changes are not saved stays.</summary>
		[TestMethod]
		public void SheetDefaults_RefusedAsAnotherClinicIsPicked_TheClinicStays() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.EasyNoClinics,"0"),(PrefName.SheetsDefaultRx,"0"));
			long clinicNum=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			long clinicNumOther=ClinicT.CreateClinic(AccessRig.NewName("Clinic ")).ClinicNum;
			Clinics.RefreshCache();
			long sheetDefNum=SheetDefs.InsertOrUpdate(new SheetDef(SheetTypeEnum.Rx) { Description=AccessRig.NewName("Rx "),SheetFieldDefs=new List<SheetFieldDef>(),IsNew=true });
			SheetDefs.RefreshCache();
			SwitchOn();
			List<string> listShown=new List<string>();
			SecurityAreaL.ActionShowOverride=listShown.Add;
			try {
				AccessRig.Run(() => {
					using FormSheetDefDefaults formSheetDefDefaults=new FormSheetDefDefaults();
					OpenPmsDental.UI.ComboBoxClinicPicker comboClinic=AccessRig.Get<OpenPmsDental.UI.ComboBoxClinicPicker>(formSheetDefDefaults,"comboClinicDefault");
					comboClinic.ClinicNumSelected=clinicNum;
					AccessRig.Call(formSheetDefDefaults,"FormSheetDefDefaults_Load");
					AccessRig.Get<OpenPmsDental.UI.ComboBox>(formSheetDefDefaults,"comboRx").SetSelectedKey<SheetDef>(sheetDefNum,x => x.SheetDefNum);
					comboClinic.ClinicNumSelected=clinicNumOther;
					_refusal=MakeRefusal("Not now.");
					AccessRig.Call(formSheetDefDefaults,"comboClinicDefault_SelectionChangeCommitted");
					Assert.AreEqual(clinicNum,comboClinic.ClinicNumSelected);
				},new[] { DialogResult.Yes });
			}
			finally {
				SecurityAreaL.ActionShowOverride=null;
			}
			StringAssert.Contains(listShown.Single(),"Not now.");
		}
		#endregion Clinics

		#region Servers, and the maintenance checks
		[TestMethod]
		public void AReplicationServer_IsSavedWithItsPreference() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.ReplicationUserQueryServer,"0"));
			SwitchOn();
			string tables=GetTables();
			AccessRig.Run(() => {
				using FormReplicationEdit formReplicationEdit=new FormReplicationEdit { ReplicationServerCur=new ReplicationServer { IsNew=true } };
				AccessRig.Call(formReplicationEdit,"FormReplicationEdit_Load");
				SetText(formReplicationEdit,"textDescript","server-2");
				SetText(formReplicationEdit,"textServerId","2");
				AccessRig.Get<OpenPmsDental.UI.CheckBox>(formReplicationEdit,"checkTempTablesAllowedServer").Checked=true;
				AccessRig.Call(formReplicationEdit,"butSave_Click");
				Assert.AreEqual(DialogResult.OK,formReplicationEdit.DialogResult);
			});
			Assert.AreEqual(tables,GetTables());
			Assert.AreEqual("0",PrefC.GetString(PrefName.ReplicationUserQueryServer));
			Assert.IsTrue(_listCalls.Single().body!["IsUserQueryServer"]!.GetValue<bool>());
		}

		///<summary>The path of this computer is stored before the server's is refused: its line is in the Audit Trail all the same.</summary>
		[TestMethod]
		public void DataPaths_TheServersPathRefused_TheLineOfWhatIsStoredIsWritten() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.AtoZfolderUsed,"0"));
			long serverId=ReplicationServers.GetServerId();
			string pathWas=OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath;
			OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath="";//as the main window sets it
			ReplicationServers.SetServerId(77);
			ReplicationServers.Insert(new ReplicationServer { Descript="server-77",ServerId=77,AtoZpath="" });
			ReplicationServers.RefreshCache();
			SwitchOn();
			try {
				AccessRig.Run(() => {
					using FormPath formPath=new FormPath();
					AccessRig.Call(formPath,"FormPath_Load");
					SetText(formPath,"textServerPath","images-of-the-server");
					_refusal=MakeRefusal("Not now.");
					AccessRig.Call(formPath,"butSave_Click");
					Assert.AreEqual(DialogResult.None,formPath.DialogResult);
					CollectionAssert.AreEqual(new string[0],AccessRig.LogTexts(_securityLogNum,EnumPermType.Setup),"Nothing is stored.");
					SetText(formPath,"textLocalPath","images-of-this-computer");
					AccessRig.Call(formPath,"butSave_Click");
					Assert.AreEqual(DialogResult.None,formPath.DialogResult);
				});
				Assert.AreEqual("images-of-this-computer",OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath);
				CollectionAssert.AreEqual(new[] { "Data Path" },AccessRig.LogTexts(_securityLogNum,EnumPermType.Setup));
				CollectionAssert.AreEqual(new[] { "updateReplicationServer","updateReplicationServer" },_listCalls.Select(x => x.operationId).ToList());
			}
			finally {
				OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath=pathWas;
				ComputerPrefs.LocalComputer.AtoZpath=pathWas;
				ComputerPrefs.Update(ComputerPrefs.LocalComputer);
				ReplicationServers.SetServerId(serverId);
				DataCore.NonQ("DELETE FROM replicationserver WHERE ServerId=77");
				ReplicationServers.RefreshCache();
			}
		}

		///<summary>READS-SETUP: a folder that is stored as a setting has the line of its save; this computer's own has none, so the API is told of it, once, and the program writes none beside.</summary>
		[TestMethod]
		public void DataPaths_TheApiIsToldOfThisComputersOwnFolder_AndOfNoOther() {
			using PrefsFor prefsFor=new PrefsFor((PrefName.AtoZfolderUsed,"0"),(PrefName.ExportPath,""));
			string pathWas=OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath;
			OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath="";//as the main window sets it
			SwitchOn();
			try {
				foreach((string control,string text,string told) in new[] { ("textExportPath","sample-export",""),("textLocalPath","images-of-this-computer","ImagePathChanged"),
					("textLocalPath","images-of-this-computer","") })
				{
					_listCalls.Clear();
					AccessRig.Run(() => {
						using FormPath formPath=new FormPath();
						AccessRig.Call(formPath,"FormPath_Load");
						SetText(formPath,control,text);
						ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Security;
						AccessRig.Call(formPath,"butSave_Click");
						Assert.AreEqual(DialogResult.OK,formPath.DialogResult);
					});
					Assert.IsTrue(System.Threading.SpinWait.SpinUntil(() => ApiConnection.AuditLines.CountQueued()==0,TimeSpan.FromSeconds(30)),"The queue empties.");
					ApiRouting.FuncIsReadRoutedOverride=null;
					Assert.AreEqual(told,string.Join(",",_listCalls.Where(x => x.operationId=="logAuditLines").SelectMany(x => x.body!["Lines"]!.AsArray()).Select(x => x!["Kind"])),control);
				}
				CollectionAssert.AreEqual(new string[0],AccessRig.LogTexts(_securityLogNum,EnumPermType.Setup));
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
				OpenPmsDentalBusiness.FileIO.FileAtoZ.LocalAtoZpath=pathWas;
				ComputerPrefs.LocalComputer.AtoZpath=pathWas;
				ComputerPrefs.Update(ComputerPrefs.LocalComputer);
			}
		}

		///<summary>With no key stored for the server the API would take the refused one for its first.</summary>
		[TestMethod]
		public void ARefusedKey_OfAServerWithoutARow_IsNotRecorded() {
			SwitchOn();
			SshHostKeys.RecordRefused("nobody.example.com",22,"ssh-ed25519","AAA");
			Assert.AreEqual(0,_listCalls.Count);
		}

		///<summary>The entries of the Audit Trail never change: DatesNoZeros names them.</summary>
		[TestMethod]
		public void DatesNoZeros_NamesTheAuditTrailsEntries_AndLeavesThem() {
			DatabaseMaintenances.DatesNoZeros(false,DbmMode.Fix);
			SecurityLogs.MakeLogEntry(EnumPermType.Setup,0,"Synthetic");
			long securityLogNum=AccessRig.MaxNum("securitylog","SecurityLogNum");
			DataCore.NonQ("UPDATE IGNORE securitylog SET DateTPrevious='0000-00-00' WHERE SecurityLogNum="+POut.Long(securityLogNum));
			string CountZeros() {
				return DataCore.GetScalar("SELECT COUNT(*) FROM securitylog WHERE DateTPrevious='0000-00-00'");
			}
			Assert.AreEqual("1",CountZeros());
			SwitchOn();
			string log=DatabaseMaintenances.DatesNoZeros(false,DbmMode.Fix);
			StringAssert.Contains(log,"Number of rows with invalid dates fixed: 0\r\nsecuritylog.DateTPrevious: not fixed, since these entries never change.");
			Assert.AreEqual("1",CountZeros());
			ApiRouting.FuncIsRoutedOverride=x => false;
			StringAssert.Contains(DatabaseMaintenances.DatesNoZeros(false,DbmMode.Fix),"Number of rows with invalid dates fixed: 1");
			Assert.AreEqual("0",CountZeros(),"With the area off as before.");
		}
		#endregion Servers, and the maintenance checks
	}
}
