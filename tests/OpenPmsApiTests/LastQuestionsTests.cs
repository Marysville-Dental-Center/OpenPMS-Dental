// What still asked the database, or wrote a line of its own there, with every area read and saved through the OpenPMS API (docs/port-notes/PLAIN-READS.md, READS-SETUP.md, "The lines of the Audit Trail"):
// a sheet that is filled here, the pairs of X-rays, the last sign-ins, and the lines that belong to a save. No database exists in this suite. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using AuditTrailLines=OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LastQuestionsTests {
		private const long PATIENT=21;
		private AreaKit _areaKit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_areaKit=new AreaKit(ApiArea.Images);
			ApiRouting.FuncIsReadRoutedOverride=x => x!=ApiArea.ReferenceData;//the lists in memory are those that a test fills
			Userods.FillCacheFromTable(B.Crud.UserodCrud.ListToTable(new List<B.Userod> { Security.CurUser },"Userod"));
			ApiRouting.FuncIsRoutedOverride=x => true;
		}

		[TestCleanup]
		public void TestCleanup() {
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			_areaKit.Dispose();
		}

		private long Add<T>(JsonObject jsonObject) where T:B.TableBase {
			jsonObject["PatNum"]=PATIENT;
			return _areaKit.Rows.Add(ApiRowTables.Get(typeof(T)),jsonObject);
		}

		private static long? ToKey(long num) {
			return num==0 ? (long?)null : num;
		}

		private static JsonObject Page(params JsonObject[] arrayItems) {
			return new JsonObject { ["Items"]=new JsonArray(arrayItems.Select(x => (JsonNode)x).ToArray()),["Next"]=null,["ServerDateTime"]="2026-12-10T10:00:00Z" };
		}

		#region The words on a treatment plan's or a payment plan's sheet
		[TestMethod]
		public void SavedPlans_ByTheirDates() {
			long treatPlanNumLate=Add<B.TreatPlan>(new JsonObject { ["TPStatus"]="Saved",["DateTP"]="2026-11-20" });
			Add<B.TreatPlan>(new JsonObject { ["TPStatus"]="Active",["DateTP"]="2026-11-01" });
			long treatPlanNumEarly=Add<B.TreatPlan>(new JsonObject { ["TPStatus"]="Saved",["DateTP"]="2026-11-03" });
			CollectionAssert.AreEqual(new[] { treatPlanNumEarly,treatPlanNumLate },TreatPlans.Refresh(PATIENT).ConvertAll(x => x.TreatPlanNum));
			_areaKit.TakeRequests();
			Assert.AreEqual(0,TreatPlans.Refresh(0).Count);
			Assert.AreEqual(0,_areaKit.TakeRequests().Count);
		}

		[TestMethod]
		public void ProceduresOfSomeCodes() {
			long AddProcedure(long codeNum,string status,string procDate) => Add<B.Procedure>(new JsonObject { ["CodeNum"]=codeNum,["ProcStatus"]=status,["ProcDate"]=procDate });
			long procNumLate=AddProcedure(901,"C","2026-11-20");
			AddProcedure(902,"C","2026-11-02");
			AddProcedure(901,"D","2026-11-02");
			long procNumEarly=AddProcedure(903,"TP","2026-11-03");
			CollectionAssert.AreEqual(new[] { procNumEarly,procNumLate },Procedures.RefreshForProcCodeNums(PATIENT,new List<long> { 901,903 }).ConvertAll(x => x.ProcNum));
			_areaKit.TakeRequests();
			Assert.AreEqual(0,Procedures.RefreshForProcCodeNums(PATIENT,new List<long>()).Count);
			Assert.AreEqual(0,_areaKit.TakeRequests().Count,"Without a code nothing is asked.");
		}

		///<summary>By the order in which they are planned; one whose appointment is complete is done.</summary>
		[TestMethod]
		public void TheFirstPlannedAppointment() {
			Assert.IsNull(Appointments.GetOneOrderedByItemOrder(PATIENT));
			long AddAppointment(string status,int itemOrder=0,long nextAptNum=0) => Add<B.Appointment>(new JsonObject { ["AptStatus"]=status,["ItemOrderPlanned"]=itemOrder,
				["AptDateTime"]=status=="Planned" ? null : "2026-11-02T09:00:00-08:00",["NextAptNum"]=nextAptNum==0 ? null : JsonValue.Create(nextAptNum) });
			long aptNumThird=AddAppointment("Planned",3);
			long aptNumSecond=AddAppointment("Planned",2);
			long aptNumFirst=AddAppointment("Planned",1);
			Assert.AreEqual(aptNumFirst,Appointments.GetOneOrderedByItemOrder(PATIENT).AptNum);
			AddAppointment("Complete",nextAptNum:aptNumFirst);
			AddAppointment("Scheduled",nextAptNum:aptNumSecond);
			Assert.AreEqual(aptNumSecond,Appointments.GetOneOrderedByItemOrder(PATIENT).AptNum,"One that is scheduled is still planned.");
			AddAppointment("Complete",nextAptNum:aptNumThird);
			Assert.AreEqual(aptNumSecond,Appointments.GetOneOrderedByItemOrder(PATIENT).AptNum);
		}

		///<summary>The super family's first, as the database answers them.</summary>
		[TestMethod]
		public void PopupsOfAFamily() {
			JsonObject MakePopup(long popupNum,long patNum,string level) => new JsonObject { ["PopupNum"]=popupNum,["PatNum"]=patNum,["Description"]="Text "+popupNum,["PopupLevel"]=level,["IsArchived"]=false,
				["PopupNumArchive"]=null,["DateTimeEntry"]="2026-11-02T09:00:00-08:00",["DateTimeDisabled"]=null,["UserNum"]=null,["ETag"]="\"1\"",["IsOver"]=false,["IsForPatient"]=true,["LName"]="Sampleton",
				["FName"]="Ann",["MiddleI"]="",["Preferred"]="" };
			_areaKit.Api.Serve(ApiOperations.ListFamilyPopups,call => {
				JsonObject page=Page(MakePopup(1,23,"Patient"),MakePopup(2,22,"Patient"),MakePopup(3,24,"SuperFamily"));
				page["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(PATIENT) };
				page["PatNum"]=PATIENT;
				return page;
			});
			CollectionAssert.AreEqual(new long[] { 3,2,1 },Popups.GetForFamily(new B.Patient { PatNum=PATIENT,Guarantor=22,SuperFamily=24 }).ConvertAll(x => x.PopupNum));
		}

		[TestMethod]
		public void APictureOnASheet_IsTheNewestOfItsCategory() {
			ImagesModuleRow Row(long docNum,long mountNum,int hour,long docCategory=5,long mountItemNum=0) => new ImagesModuleRow { DocNum=ToKey(docNum),MountNum=ToKey(mountNum),
				DocCategory=docCategory,MountItemNum=ToKey(mountItemNum),DateCreated=new DateTimeOffset(2026,11,2,hour,0,0,TimeSpan.Zero) };
			List<ImagesModuleRow> listRows=new List<ImagesModuleRow> { Row(81,0,9),Row(82,0,11),Row(83,0,15,mountItemNum:31),Row(84,0,16,docCategory:6),Row(0,41,10) };
			Assert.AreEqual("82",SheetPictureReads.GetFieldValue(listRows,5));
			listRows.Add(Row(0,42,11));
			Assert.AreEqual("MountNum:42",SheetPictureReads.GetFieldValue(listRows,5),"Of the same time the mount.");
			Assert.AreEqual("",SheetPictureReads.GetFieldValue(listRows,7));
		}

		[TestMethod]
		public void SubscribersOfNobody_AreNotAskedFor() {
			_areaKit.TakeRequests();
			Assert.AreEqual(0,InsSubs.GetMany(null).Count+InsSubs.GetMany(new List<long>()).Count);
			Assert.AreEqual(0,_areaKit.TakeRequests().Count);
		}
		#endregion The words on a treatment plan's or a payment plan's sheet

		///<summary>Moving images to another patient asks which are kept twice, when the API wants the size of an image.</summary>
		[TestMethod]
		public void PairsOfXRays_ComeFromTheApi_InPages() {
			List<string> listAsked=new List<string>();
			_areaKit.Api.Serve(ApiOperations.ListDocumentPairs,call => {
				listAsked.Add(call.Query["DocNums"]+" "+call.Query["Offset"]);
				bool isFirst=call.Query["Offset"]=="0";
				JsonObject page=Page(new JsonObject { ["DocumentPairNum"]=isFirst ? 2 : 1,["DocNumOriginal"]=isFirst ? 84 : 82,["DocNumDisplay"]=isFirst ? 83 : 81,["DateTCreated"]="2026-11-02T09:00:00-08:00" });
				page["Next"]=isFirst ? "more" : null;
				return page;
			});
			Assert.AreEqual("1 82 81, 2 84 83",string.Join(", ",DocumentPairs.GetForDocs(new List<long> { 81,83,83,0 }).Select(x => x.DocumentPairNum+" "+x.DocNumOriginal+" "+x.DocNumDisplay)));
			Assert.AreEqual("81,83 0|81,83 1",string.Join("|",listAsked));
			Assert.AreEqual(0,DocumentPairs.GetForDocs(new List<long>()).Count);
			Assert.AreEqual(2,listAsked.Count);
		}

		///<summary>The original of the group is the first of the module's list: only it keeps its name in small letters.</summary>
		[TestMethod]
		public void CopyingToTheClones_AsksForNoLinks() {
			long patNumOriginal=Add<B.Patient>(new JsonObject { ["LName"]="Sampleton",["FName"]="Ann" });
			long patNumClone=Add<B.Patient>(new JsonObject { ["LName"]="SAMPLETON",["FName"]="ANN" });
			_areaKit.Api.Serve(ApiOperations.SyncPatientClones,call => JsonNode.Parse("{\"Patients\":["+string.Join(",",new[] { patNumOriginal,patNumClone }.Select(x =>
				"{\"PatNum\":"+x+",\"Changes\":[{\"Field\":\"LName\",\"Was\":\"\",\"Now\":\"\"}]}"))+"]}"));
			UserGroupAttaches.FillCacheFromTable(B.Crud.UserGroupAttachCrud.ListToTable(new List<B.UserGroupAttach> { new B.UserGroupAttach { UserGroupAttachNum=1,UserNum=77,UserGroupNum=3 } },
				"UserGroupAttach"));
			GroupPermissions.FillCacheFromTable(B.Crud.GroupPermissionCrud.ListToTable(new List<B.GroupPermission> { new B.GroupPermission { GroupPermNum=1,UserGroupNum=3,
				PermType=EnumPermType.PatientEdit } },"GroupPermission"));
			Security.CurUser=new B.Userod { UserNum=77,UserName="Synthetic" };//somebody who may edit patients
			B.Patient patient=Patients.GetMultPats(new List<long> { Add<B.Patient>(new JsonObject { ["LName"]="EXAMPLE",["FName"]="ANN" }) }).Single();//as the others but for the name
			Assert.IsTrue(Patients.SynchronizeClones(patient,new B.Family(new List<B.Patient> { patient }),new List<B.InsPlan>(),new List<B.InsSub>(),new List<B.Benefit>(),new List<B.PatPlan>(),out string changes,
				new List<long> { patNumOriginal,patient.PatNum,patNumClone }));
			StringAssert.Contains(changes,"Last Name changed from Sampleton to Example\r\n");
			StringAssert.Contains(changes,"Last Name changed from SAMPLETON to EXAMPLE\r\n");
		}

		///<summary>A stock count whose post did not finish: the program shows it from the API's answer, and says who is posting it when it may not be resumed yet.</summary>
		[TestMethod]
		public void AResumedStockCount_IsTheOpenOne() {
			_areaKit.Api.Serve(ApiOperations.GetSupplyCountOpen,call => new JsonObject { ["Count"]=new JsonObject { ["SupplyCountNum"]=31,["UserNum"]=7,["DateTimeEntry"]="2026-11-02T09:00:00-08:00",
				["CountStatus"]="Open",["UserNumClosed"]=null,["DateTimeClosed"]=null,["Reason"]="" },["CountLines"]=2,["IsPostStopped"]=false });
			_areaKit.Api.Serve(ApiOperations.ResumeSupplyCount,call => new JsonObject { ["SupplyCountNum"]=31 });
			Assert.AreEqual((31L,SupplyCountStatus.Open),(InventoryTracking.ResumeCount(31).SupplyCountNum,InventoryTracking.ResumeCount(31).CountStatus));
			_areaKit.Api.Serve(ApiOperations.ResumeSupplyCount,call => throw new FakeSetupListsApi.Refusal(409,"count_posting",""));
			StringAssert.StartsWith(Assert.ThrowsExactly<ApplicationException>(() => InventoryTracking.ResumeCount(31)).Message,"The stock count is being posted by");
		}

		#region The last sign-ins, in Windows Accounts
		private static WindowsAccountFacts ReadFacts(params long[] arrayUserNums) {
			return WindowsAccountList.ReadFacts(new DirectoryOfNobody(),"",arrayUserNums.Select(x => new B.Userod { UserNum=x,UserName="User"+x,DomainUser="domain\\user"+x }).ToList());
		}

		private static List<string> GetTexts(WindowsAccountFacts windowsAccountFacts,params long[] arrayUserNums) {
			return WindowsAccountList.Build(arrayUserNums.Select(x => new B.Userod { UserNum=x,UserName="User"+x,DomainUser="domain\\user"+x }).ToList(),windowsAccountFacts,"",x => "",x => false)
				.ConvertAll(x => x.GetLastUsedText());
		}

		private sealed class DirectoryOfNobody:IDomainDirectory {
			public DirectoryReply CheckPassword(string ldapPath,string accountName,string password) => throw new InvalidOperationException("The window never tries a password.");
			public DirectoryAccountState GetAccountState(string ldapPath,string accountName) => DirectoryAccountState.Missing;
			public List<DirectoryAccount> GetAccounts(string ldapPath) => new List<DirectoryAccount>();
			public string GetDomainObjectGuid(string ldapPath) => "";
			public string GetDistinguishedName(string ldapPath) => "DC=example,DC=com";
			public string GetDefaultNamingContext() => "DC=example,DC=com";
		}

		[TestMethod]
		public void WhenSomebodySignedInLast_IsTheirNewestSession() {
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			_areaKit.Api.Serve(ApiOperations.ListAuthSessions,call => {
				Assert.AreEqual("Staff 1",call.Query["Kind"]+" "+call.Query["Limit"]);
				string? dateTimeStart=(call.Query["UserNum"]+call.Query["State"]) switch { "7Active"=>"2026-12-10T08:00:00Z","7Ended"=>"2026-12-09T08:00:00Z","8Ended"=>"2026-12-01T08:00:00Z",_=>null };
				return dateTimeStart==null ? Page() : Page(new JsonObject { ["SessionNum"]=1,["ClientNum"]=1,["Kind"]="Staff",["State"]=call.Query["State"],["UserNum"]=long.Parse(call.Query["UserNum"]),
					["DateTimeStart"]=dateTimeStart,["ExpiresAt"]="2026-12-31T08:00:00Z" });
			});
			WindowsAccountFacts windowsAccountFacts=ReadFacts(7,8,9);
			CollectionAssert.AreEquivalent(new long[] { 7,8 },windowsAccountFacts.DictLastUsed.Keys.ToList());
			Assert.AreEqual(PracticeClock.FromApi(new DateTimeOffset(2026,12,10,8,0,0,TimeSpan.Zero)),windowsAccountFacts.DictLastUsed[7]);
			Assert.IsNotNull(windowsAccountFacts.ListAccounts);
			Assert.AreEqual("Not known",GetTexts(windowsAccountFacts,7,8,9)[2],"The service doesn't say since when it knows sessions, so nobody says never.");
		}

		///<summary>The accounts of the domain are shown all the same: this is the window in which everybody is linked.</summary>
		[TestMethod]
		public void WithoutAnAnswer_TheAccountsAreThere_AndTheSignInsAreNotKnown() {
			DomainLogin.FuncIsWindowsAccountsOnlyOverride=() => true;
			_areaKit.Api.Serve(ApiOperations.ListAuthSessions,call => throw new FakeSetupListsApi.Refusal(403,"not_granted",""));
			WindowsAccountFacts windowsAccountFacts=ReadFacts(7);
			Assert.IsNotNull(windowsAccountFacts.ListAccounts);
			Assert.AreEqual("",windowsAccountFacts.Problem);
			Assert.AreEqual("Not known",GetTexts(windowsAccountFacts,7)[0]);
		}
		#endregion The last sign-ins, in Windows Accounts

		#region The lines of a save
		[TestMethod]
		public void ALineOfASave_IsTheProgramsOnlyWhileTheLinesAre() {
			int count=0;
			AuditTrailLines.EnterOwn(() => count++);
			Assert.AreEqual(0,count,"The OpenPMS API writes it with the save.");
			ApiRouting.FuncIsReadRoutedOverride=x => false;
			AuditTrailLines.EnterOwn(() => count++);
			Assert.AreEqual(1,count);
		}

		///<summary>Each of these stood in the way after the save: without a database the line can't be written here.</summary>
		[TestMethod]
		public void TheLinesOfASave_AreEnteredAsSuch() {
			foreach((string[] arrayPath,string line) in new[] {
				(new[] { "OpenPmsDentalBusiness","Logic","ClaimsEditRouted.cs" },"isNew ? EnumPermType.InsPayCreate : EnumPermType.InsPayEdit"),
				(new[] { "OpenPmsDentalBusiness","Logic","ClaimAttachmentSave.cs" },"$\"Removed attachment {"),
				(new[] { "OpenPmsDental","Forms","FormEtrans835Edit.cs" },"\"ERA EOB window opened for \""),
				(new[] { "OpenPmsDental","Forms","FormHL7DefEdit.cs" },": patients can be added in this program."),
				(new[] { "OpenPmsDental","Forms","FormMedLabEdit.cs" }," pdf was created"),
				(new[] { "OpenPmsDental","Forms","FormOrthoAutoClaims.cs" },"\"Automatic ortho procedure and claim generated for\""),
				(new[] { "OpenPmsDental","Forms","FormTransworldSetup.cs" },"stringBuilderLogText.ToString()"),
				(new[] { "OpenPmsDental","Forms Reports","FormRpUdsPlus.cs" },"\"UDS+ Dental Services patient-level file saved for \""),
				(new[] { "OpenPmsDentalBusiness","Data Interface","PredetPreAuths.cs" },"\"Predetermination sent by Open PMS as the provider decided.\""),
				(new[] { "OpenPmsDentalBusiness","Eclaims","OpenPmsApiClaimDelivery.cs" },"MakeSendAgainLogText(deliveryNum),claim.ClaimNum") })
			{
				string source=ApiAreaTests.ReadSource(arrayPath);
				int index=source.IndexOf(line,StringComparison.Ordinal);
				Assert.IsTrue(index>0,arrayPath.Last()+": "+line);
				string before=source.Substring(0,index);
				int idxStatement=Math.Max(before.LastIndexOf(";\r\n",StringComparison.Ordinal),before.LastIndexOf("{\r\n",StringComparison.Ordinal));
				Assert.IsTrue(before.LastIndexOf("AuditTrailLines.EnterOwn(() => ",StringComparison.Ordinal)>idxStatement,arrayPath.Last());
			}
			StringAssert.Contains(ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormPayment.cs"),"i<_listPaySplits.Count && !OpenPmsDentalBusiness.Api.SecurityArea.AuditTrailLines.IsOn()","a cancel has no line");
			StringAssert.Contains(ApiAreaTests.ReadSource("OpenPmsDental","Forms","FormRxEdit.cs"),"PrescriptionSaves.SavePrinted(new List<RxPat> { _rxPat },");
		}
		#endregion The lines of a save
	}
}
