// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md): the setup lists of part 2 once they are routed, against the fake API (FakeRowsApi, FakeSetupWholesApi):
// plain rows, places in a list, capture settings, scheduled processes, the write guard and what windows show. The records saved whole are in
// SetupLists2Tests.Wholes.cs. No database exists in this suite, so a routed writer that touches one fails; with the area off the API is never asked.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public partial class SetupLists2Tests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private readonly List<string> _listLog=new List<string>();
		private readonly List<string> _listShown=new List<string>();

		private FakeSetupWholesApi Fake => _server.SetupWholes!;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.Rows=new FakeRowsApi(ApiRowTables.All.ToArray());
			_server.SetupWholes=new FakeSetupWholesApi();
			_transport=ApiTestKit.CreateTransport(_server.Address,_listLog);
			ApiSession apiSession=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiRows.FuncGetSessionOverride=() => apiSession;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.SetupLists;
			SetupListsL.ActionShowOverride=_listShown.Add;
			_server.ClearRequests();
		}

		[TestCleanup]
		public void TestCleanup() {
			OpenPmsDentalBusiness.Api.Hl7.Hl7Calls.FuncIsExchangedOverride=null;
			OpenPmsDentalBusiness.Api.Hl7.Hl7Calls.IsSendAgainKnownOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRows.FuncGetSessionOverride=null;
			SetupListsL.ActionShowOverride=null;
			_transport.Dispose();
			_server.Dispose();
		}

		///<summary>"METHOD path" of every request since the last call, and forgets them.</summary>
		private List<string> TakeRequests() {
			List<string> listRequests=_server.GetRequests().Select(x => x.Method+" "+x.PathAndQuery.Substring("/api/v1".Length)).ToList();
			_server.ClearRequests();
			return listRequests;
		}

		private JsonObject GetBodySent() {
			return JsonNode.Parse(_server.GetRequests().Last(x => x.Method!="GET").Body)!.AsObject();
		}

		///<summary>One field of every row of a list, "null" for none.</summary>
		private static string Texts(JsonNode? jsonNode,string field) {
			return string.Join(";",jsonNode!.AsArray().Select(x => x![field]?.ToString()??"null"));
		}

		#region Plain rows
		///<summary>Each class's own Insert, Update and Delete: through the API, and nothing in the database. The adapter's rules are ApiRowsTests'.</summary>
		[TestMethod]
		public void PlainRows_EveryWriterThroughTheApi_WithNoDatabase() {
			Walk("/procapptcolors",new ProcApptColor { CodeRange="D1000-D1999",ColorText=Color.Red },x => x.ProcApptColorNum,ProcApptColors.Insert,
				x => x.CodeRange="D2000",ProcApptColors.Update,x => ProcApptColors.Delete(x.ProcApptColorNum));
			Walk("/questiondefs",new QuestionDef { Description="Do you snore?" },x => x.QuestionDefNum,QuestionDefs.Insert,x => x.Description="Do you smoke?",
				QuestionDefs.Update,QuestionDefs.Delete);
			Walk("/sigelementdefs",new SigElementDef { SigText="Room 1",LightColor=Color.White },x => x.SigElementDefNum,SigElementDefs.Insert,x => x.SigText="Room 2",
				SigElementDefs.Update,SigElementDefs.Delete);
			Walk("/sigbutdefs",new SigButDef { ButtonText="Ready" },x => x.SigButDefNum,SigButDefs.Insert,x => x.ButtonText="Now",SigButDefs.Update,SigButDefs.Delete);
			Walk("/procbuttonquicks",new ProcButtonQuick { Description="MO" },x => x.ProcButtonQuickNum,ProcButtonQuicks.Insert,x => x.Surf="MO",ProcButtonQuicks.Update,
				x => ProcButtonQuicks.Delete(x.ProcButtonQuickNum));
			Walk("/imageadjustpresets",new ImageAdjustPreset { Description="Soft" },x => x.ImageAdjustPresetNum,ImageAdjustPresets.Insert,x => x.Sharpen=10,
				ImageAdjustPresets.Update,x => ImageAdjustPresets.Delete(x.ImageAdjustPresetNum));
			Walk("/imagingdevices",new ImagingDevice { Description="Sensor" },x => x.ImagingDeviceNum,ImagingDevices.Insert,x => x.TwainName="Synthetic TWAIN",
				ImagingDevices.Update,x => ImagingDevices.Delete(x.ImagingDeviceNum));
			Walk("/userqueries",new UserQuery { Description="Count",QueryText="SELECT 1" },x => x.QueryNum,UserQueries.Insert,x => x.IsReleased=true,UserQueries.Update,
				UserQueries.Delete);
			Walk("/apptfielddefs",new ApptFieldDef { FieldName="Lab",PickList="" },x => x.ApptFieldDefNum,ApptFieldDefs.Insert,x => x.FieldName="Lab case",
				ApptFieldDefs.Update,ApptFieldDefs.Delete);
		}

		private void Walk<T>(string collection,T row,Func<T,long> funcGetKey,Func<T,long> funcInsert,Action<T> actionChange,Action<T,T> actionUpdate,
			Action<T> actionDelete) where T:TableBase
		{
			long key=funcInsert(row);
			Assert.AreEqual(key,funcGetKey(row),collection+": the new key is put into the row.");
			T rowOld=SetupListsL.Copy(row);
			actionChange(row);
			actionUpdate(row,rowOld);
			actionDelete(row);
			CollectionAssert.AreEqual(new[] { "POST "+collection,"GET "+collection+"/"+key,"PUT "+collection+"/"+key,"GET "+collection+"/"+key,
				"DELETE "+collection+"/"+key },TakeRequests(),collection);
		}

		[TestMethod]
		public void EveryPlainTableOfPart2_IsListedAsRouted() {
			CollectionAssert.IsSubsetOf(new[] { typeof(ProcApptColor),typeof(QuestionDef),typeof(SigElementDef),typeof(SigButDef),typeof(ProcButtonQuick),
				typeof(ImageAdjustPreset),typeof(ImagingDevice),typeof(UserQuery) },ApiSetupLists.TypesRouted.ToList());
			List<string> listOperationIds=ApiRouting.GetOperationIds(ApiArea.SetupLists).ToList();
			CollectionAssert.IsSubsetOf(new[] { "saveAutoCode","reorderMountDefs","saveHL7Def","saveImagingDeviceSettings","createScheduledProcess",
				"getApptFieldDef","createApptFieldDef","updateApptFieldDef","deleteApptFieldDef" },listOperationIds,
				"The server must serve every operation the area uses.");
			CollectionAssert.AllItemsAreUnique(listOperationIds);
		}

		[TestMethod]
		public void ApptField_InUse_IsRefusedInTheProgramsWords_NamedByTheApi() {
			ApiRowTable apiRowTable=ApiRowTables.Get(typeof(ApptFieldDef));
			long key=_server.Rows!.Add(apiRowTable,new JsonObject { ["FieldName"]="Lab" });
			_server.Rows.DictInUse[key]=new JsonArray(new JsonObject { ["kind"]="Appointment",["num"]=31,["text"]="record 31",["name"]="Example, Ann 2026-03-02" });
			_server.Rows.CountInUse=4;
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => ApptFieldDefs.Delete(new ApptFieldDef { ApptFieldDefNum=key,FieldName="Lab" }));
			StringAssert.StartsWith(ex.Message,"Not allowed to delete. Already in use by 4 appointments, including");
			StringAssert.Contains(ex.Message,"Example, Ann 2026-03-02");
		}

		[TestMethod]
		public void TrySave_Refused_IsShown_AndTheRowIsAsItWasLoaded() {
			ProcApptColor procApptColor=new ProcApptColor { CodeRange="D1000",ColorText=Color.Red };
			ProcApptColors.Insert(procApptColor);
			ProcApptColor procApptColorOld=SetupListsL.Copy(procApptColor);
			_server.Rows!.ChangeElsewhere(ApiRowTables.Get(typeof(ProcApptColor)),procApptColor.ProcApptColorNum,"CodeRange","D9999");
			procApptColor.CodeRange="D2000";
			Assert.IsFalse(SetupListsL.TrySave(() => ProcApptColors.Update(procApptColor,procApptColorOld),procApptColor,procApptColorOld));
			Assert.AreEqual("D1000",procApptColor.CodeRange,"The list's own object shows nothing that was not saved.");
			Assert.AreEqual(1,_listShown.Count);
			StringAssert.Contains(_listShown[0],"was changed on another computer");
			Assert.IsTrue(SetupListsL.TrySave(() => { }));
		}
		#endregion Plain rows

		#region Places in a list
		[TestMethod]
		public void Moves_OneRequest_WithOnlyTheRowsThatMove_AndEqualPlacesHealed() {
			QuestionDef[] arrayQuestionDefs=Enumerable.Range(0,4).Select(x => new QuestionDef { QuestionDefNum=11+x,ItemOrder=x }).ToArray();
			QuestionDefs.MoveUp(2,arrayQuestionDefs);
			Assert.AreEqual("{\"Items\":[{\"QuestionDefNum\":13,\"ItemOrder\":1},{\"QuestionDefNum\":12,\"ItemOrder\":2}]}",GetBodySent().ToJsonString());
			CollectionAssert.AreEqual(new[] { 0,2,1,3 },arrayQuestionDefs.Select(x => x.ItemOrder).ToArray(),"Saved places are put into the rows.");
			CollectionAssert.AreEqual(new[] { "POST /questiondefs/Reorder" },TakeRequests());
			//Two rows with one place, as an unfinished save could leave them.
			List<SigElementDef> listSigElementDefs=new List<SigElementDef> { new SigElementDef { SigElementDefNum=21 },new SigElementDef { SigElementDefNum=22 },
				new SigElementDef { SigElementDefNum=23,ItemOrder=2 } };
			SigElementDefs.MoveDown(1,listSigElementDefs);
			Assert.AreEqual("23;22",Texts(GetBodySent()["Items"],"SigElementDefNum"));
			Assert.AreEqual("1;2",Texts(GetBodySent()["Items"],"ItemOrder"));
			ImagingDevices.Move(new List<ImagingDevice> { new ImagingDevice { ImagingDeviceNum=31 },new ImagingDevice { ImagingDeviceNum=32,ItemOrder=1 } },0,isUp:false);
			Assert.AreEqual("32;31",Texts(GetBodySent()["Items"],"ImagingDeviceNum"));
			MountDefs.Move(new List<B.MountDef> { new B.MountDef { MountDefNum=41 },new B.MountDef { MountDefNum=42,ItemOrder=1 } },1,isUp:true);
			PatFieldDefs.Move(new List<PatFieldDef> { new PatFieldDef { PatFieldDefNum=51 },new PatFieldDef { PatFieldDefNum=52,ItemOrder=1 } },1,isUp:true);
			ApptFieldDefs.Move(new List<ApptFieldDef> { new ApptFieldDef { ApptFieldDefNum=61 },new ApptFieldDef { ApptFieldDefNum=62,ItemOrder=1 } },1,isUp:true);
			ProcButtons.Move(new[] { new ProcButton { ProcButtonNum=71 },new ProcButton { ProcButtonNum=72,ItemOrder=1 } },1,isUp:true);
			CollectionAssert.AreEqual(new[] { "POST /sigelementdefs/Reorder","POST /imagingdevices/Reorder","POST /mountdefs/Reorder","POST /patfielddefs/Reorder",
				"POST /apptfielddefs/Reorder","POST /procbuttons/Reorder" },TakeRequests());
		}

		[TestMethod]
		public void Move_Refused_TheRowsKeepTheirPlaces() {
			Fake.NextRefusal=FakeSetupWholesApi.MakeProblem(422,"validation_failed","A row is gone.");
			QuestionDef[] arrayQuestionDefs=new[] { new QuestionDef { QuestionDefNum=11 },new QuestionDef { QuestionDefNum=12,ItemOrder=1 } };
			Assert.IsFalse(SetupListsL.TrySave(() => QuestionDefs.MoveUp(1,arrayQuestionDefs)));
			CollectionAssert.AreEqual(new[] { 0,1 },arrayQuestionDefs.Select(x => x.ItemOrder).ToArray());
			CollectionAssert.AreEqual(new[] { "A row is gone." },_listShown);
		}

		[TestMethod]
		public void MessageButtons_OnlyThoseThatMoved_AndNothingWhenNoneDid() {
			SigButDefs.FillCacheFromTable(B.Crud.SigButDefCrud.ListToTable(new List<SigButDef> { new SigButDef { SigButDefNum=1,ButtonText="A",ComputerName="" },
				new SigButDef { SigButDefNum=2,ButtonText="B",ButtonIndex=1,ComputerName="" } },"SigButDef"));
			SigButDef[] arraySigButDefs=SigButDefs.GetByComputer("");
			Assert.IsFalse(SigButDefs.UpdateButtonIndexIfChanged(arraySigButDefs));
			Assert.AreEqual(0,TakeRequests().Count,"The window closes without the API when nothing moved.");
			arraySigButDefs[1].ButtonIndex=7;
			Assert.IsTrue(SigButDefs.UpdateButtonIndexIfChanged(arraySigButDefs));
			Assert.AreEqual("{\"Items\":[{\"SigButDefNum\":2,\"ButtonIndex\":7}]}",GetBodySent().ToJsonString(),"Places may have gaps.");
		}
		#endregion Places in a list

		#region Capture settings and scheduled processes
		[TestMethod]
		public void CaptureSettings_ByTheSignature_WithTheLogText_AndTheWordsTheirWindowKnows() {
			string signature=B.ImagingDeviceSettings.GetSignature(new List<ImagingDeviceSetting> { new ImagingDeviceSetting { ImagingDeviceSettingNum=1,SettingKey="Bits",
				SettingValue="16",DateTEdit=new DateTime(2026,3,2,8,0,0) } });
			List<ImagingDeviceSetting> listNew=new List<ImagingDeviceSetting> { new ImagingDeviceSetting { SettingKey="Bits",SettingValue="14" } };
			Fake.ETagDeviceSettings="\""+signature+"\"";
			ImagingDeviceSettingsSave.Save(12,signature,listNew,"Capture device settings saved (test): Device=12");
			JsonObject jsonObject=GetBodySent();
			Assert.AreEqual("[{\"SettingKey\":\"Bits\",\"SettingValue\":\"14\"}]",jsonObject["Items"]!.ToJsonString());
			Assert.AreEqual("Capture device settings saved (test): Device=12",(string)jsonObject["LogText"]!);
			CollectionAssert.AreEqual(new[] { "PUT /imagingdevices/12/Settings" },TakeRequests());
			Fake.ETagDeviceSettings="\"other\"";
			Assert.AreEqual(B.ImagingDeviceSettings.TEXT_CHANGED,Assert.ThrowsExactly<ApplicationException>(() => ImagingDeviceSettingsSave.Save(12,signature,listNew,"x")).Message);
			Fake.NextRefusal=FakeSetupWholesApi.MakeProblem(409,"record_busy","Busy.");
			Assert.AreEqual(ApiException.GetBusyText(),Assert.ThrowsExactly<ApplicationException>(() => ImagingDeviceSettingsSave.Save(12,signature,listNew,"x")).Message);
		}

		[TestMethod]
		public void ScheduledProcess_AddedChangedDeleted_AndADuplicateInTheProgramsWords() {
			B.ScheduledProcess scheduledProcess=new B.ScheduledProcess { ScheduledAction=ScheduledActionEnum.Statements,TimeToRun=new DateTime(2026,3,2,6,30,0) };
			ScheduledProcesses.Insert(scheduledProcess);
			JsonObject jsonObject=GetBodySent();
			Assert.AreEqual("Statements",(string)jsonObject["ScheduledAction"]!);
			Assert.AreEqual("Daily",(string)jsonObject["FrequencyToRun"]!);
			StringAssert.StartsWith((string)jsonObject["TimeToRun"]!,"2026-03-02T06:30:00");
			Assert.IsTrue(scheduledProcess.ScheduledProcessNum>0);
			B.ScheduledProcess scheduledProcessOld=scheduledProcess.Copy();
			TakeRequests();
			ScheduledProcesses.Update(scheduledProcess,scheduledProcessOld);
			Assert.AreEqual(0,TakeRequests().Count);
			scheduledProcess.TimeToRun=scheduledProcess.TimeToRun.AddHours(1);
			ScheduledProcesses.Update(scheduledProcess,scheduledProcessOld);
			CollectionAssert.AreEqual(new[] { "GET /scheduledprocesses/"+scheduledProcess.ScheduledProcessNum,"PUT /scheduledprocesses/"+scheduledProcess.ScheduledProcessNum },
				TakeRequests());
			scheduledProcess.TimeToRun=scheduledProcess.TimeToRun.AddHours(1);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => ScheduledProcesses.Update(scheduledProcess,scheduledProcessOld),"Its row is not the one loaded.");
			Fake.NextRefusal=FakeSetupWholesApi.MakeProblem(400,"duplicate","Duplicate.");
			ApiException ex=Assert.ThrowsExactly<ApiException>(() => ScheduledProcesses.Insert(new B.ScheduledProcess { TimeToRun=DateTime.Today }));
			Assert.AreEqual("There is an identical Action already scheduled for that time and frequency.",ex.Message);
			ScheduledProcesses.Delete(scheduledProcess.ScheduledProcessNum);
			Assert.IsNull(Fake.Get("scheduledprocesses",scheduledProcess.ScheduledProcessNum));
		}
		#endregion Capture settings and scheduled processes

		#region The write guard
		///<summary>The writers of rows that the API saves only with their record, or in another way: routed, they refuse before anything is written.
		///</summary>
		[TestMethod]
		public void RowsOfARecord_AreNeverWrittenDirectly_OnceRouted() {
			List<Action> listActions=GetInnerWriters();
			for(int i=0;i<listActions.Count;i++) {
				InvalidOperationException ex=Assert.ThrowsExactly<InvalidOperationException>(listActions[i],"Writer "+i);
				StringAssert.Contains(ex.Message,"through the OpenPMS API");
			}
			Assert.AreEqual(0,TakeRequests().Count);
		}

		///<summary>With the area off the writers go on to the database, which this suite does not have, and the API is not asked. A few of each kind: every try to
		///connect takes seconds. What the direct code writes is SetupListsDirectTests' (ODOPTSTests).</summary>
		[TestMethod]
		public void AreaOff_TheDirectCodeRuns_AndTheApiIsNotAsked() {
			ApiRouting.FuncIsRoutedOverride=x => false;
			List<Action> listActions=new List<Action> {
				() => QuestionDefs.Delete(new QuestionDef { QuestionDefNum=1 }),
				() => RxAlerts.Insert(new B.RxAlert()),
				() => MountDefs.Delete(1),
				() => ImagingDevices.Move(new List<ImagingDevice> { new ImagingDevice { ImagingDeviceNum=1 },new ImagingDevice { ImagingDeviceNum=2 } },0,false),
				() => AutoCodes.SetToDefault(),
			};
			for(int i=0;i<listActions.Count;i++) {
				Exception? exception=null;
				try {
					listActions[i]();
				}
				catch(Exception ex) {
					exception=ex;
				}
				Assert.IsNotNull(exception,"Writer "+i+" did not reach the database.");
				Assert.IsFalse(exception is ApiException || exception.Message.Contains("through the OpenPMS API"),"Writer "+i+": "+exception);
			}
			Assert.AreEqual(0,TakeRequests().Count);
		}

		private static List<Action> GetInnerWriters() {
			return new List<Action> {
				() => AutoCodes.Insert(new B.AutoCode()),
				() => AutoCodes.Update(new B.AutoCode { AutoCodeNum=1 }),
				() => AutoCodeItems.Insert(new B.AutoCodeItem()),
				() => AutoCodeItems.Update(new B.AutoCodeItem { AutoCodeItemNum=1 }),
				() => AutoCodeItems.Delete(new B.AutoCodeItem { AutoCodeItemNum=1 }),
				() => AutoCodeConds.Insert(new AutoCodeCond()),
				() => AutoCodeConds.DeleteForItemNum(1),
				() => ProcButtons.Insert(new B.ProcButton()),
				() => ProcButtons.Update(new B.ProcButton { ProcButtonNum=1 }),
				() => ProcButtonItems.Insert(new ProcButtonItem()),
				() => ProcButtonItems.DeleteAllForButton(1),
				() => ProcButtonItemVisits.InsertMany(new List<ProcButtonItemVisit> { new ProcButtonItemVisit { ProcButtonItemNum=1,Visit=1 } }),
				() => RxDefs.Insert(new B.RxDef()),
				() => RxDefs.Update(new B.RxDef { RxDefNum=1 }),
				() => RxAlerts.Insert(new B.RxAlert()),
				() => RxAlerts.Update(new B.RxAlert { RxAlertNum=1 }),
				() => RxAlerts.Delete(new B.RxAlert { RxAlertNum=1 }),
				() => MountDefs.Insert(new B.MountDef()),
				() => MountDefs.Update(new B.MountDef { MountDefNum=1 }),
				() => MountItemDefs.Insert(new B.MountItemDef()),
				() => MountItemDefs.Delete(1),
				() => MountItemDefs.DeleteForMount(1),
				() => MountItemDefGuides.Upsert(new B.MountItemDefGuide { MountItemDefNum=1 }),
				() => MountItemDefGuides.DeleteForMountItemDef(1),
				() => MountItemDefGuides.DeleteForMountDef(1),
				() => PatFieldDefs.Insert(new PatFieldDef()),
				() => PatFieldDefs.Update(new PatFieldDef { PatFieldDefNum=1 }),
				() => PatFieldPickItems.Insert(new B.PatFieldPickItem()),
				() => PatFieldPickItems.Update(new B.PatFieldPickItem { PatFieldPickItemNum=1 }),
				() => PatFieldPickItems.Delete(1),
				() => HL7Defs.Insert(new B.HL7Def()),
				() => HL7Defs.Update(new B.HL7Def { HL7DefNum=1 }),
				() => HL7DefMessages.Insert(new B.HL7DefMessage()),
				() => HL7DefMessages.Update(new B.HL7DefMessage { HL7DefMessageNum=1 }),
				() => HL7DefMessages.Delete(1),
				() => HL7DefSegments.Insert(new B.HL7DefSegment()),
				() => HL7DefSegments.Update(new B.HL7DefSegment { HL7DefSegmentNum=1 }),
				() => HL7DefSegments.Delete(1),
				() => HL7DefFields.Insert(new B.HL7DefField()),
				() => HL7DefFields.Update(new B.HL7DefField { HL7DefFieldNum=1 }),
				() => HL7DefFields.Delete(1),
				() => ApptFieldDefs.UpdateItemOrders(new List<ApptFieldDef> { new ApptFieldDef { ApptFieldDefNum=1 } }),
				() => B.ImagingDeviceSettings.DeleteForDevice(1),
			};
		}
		#endregion The write guard

		#region What windows show
		///<summary>Bug 28: the window numbers the fields again only when it writes to the database itself, so through the API a new field took the place of another one
		///once a field had been deleted. A hidden field counts too.</summary>
		[TestMethod]
		public void AppointmentField_ANewOneAfterADeletion_GoesAfterEveryOther() {
			FieldDefLinks.FillCacheFromTable(B.Crud.FieldDefLinkCrud.ListToTable(new List<FieldDefLink> { new FieldDefLink { FieldDefLinkNum=1,FieldDefNum=63,
				FieldDefType=FieldDefTypes.Appointment,FieldLocation=FieldLocations.AppointmentEdit } },"FieldDefLink"));
			ApptFieldDef? apptFieldDef=null;
			BPROCTests.WindowRig.Run(() => {
				using FormApptFieldDefs formApptFieldDefs=new FormApptFieldDefs();
				BPROCTests.WindowRig.Set(formApptFieldDefs,"_listApptFieldDefs",new List<ApptFieldDef> { new ApptFieldDef { ApptFieldDefNum=61,FieldName="A" },
					new ApptFieldDef { ApptFieldDefNum=62,FieldName="B",ItemOrder=1 },new ApptFieldDef { ApptFieldDefNum=63,FieldName="Hidden",ItemOrder=3 } });
				formApptFieldDefs.GetType().GetMethod("FillListMain",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!.Invoke(formApptFieldDefs,null);
				apptFieldDef=(ApptFieldDef)formApptFieldDefs.GetType().GetMethod("MakeNew",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(formApptFieldDefs,null)!;
			});
			Assert.AreEqual(4,apptFieldDef!.ItemOrder);
		}

		[TestMethod]
		public void InvalidLists_RefreshThisComputerAlone_WhenTheApiSignals() {
			List<ValidEventArgs> listArgs=new List<ValidEventArgs>();
			EventHandler<ValidEventArgs> eventHandler=(sender,e) => listArgs.Add(e);
			DataValid.EventInvalid+=eventHandler;
			try {
				SetupListsL.SetInvalid(InvalidType.AutoCodes);
				ApiRouting.FuncIsRoutedOverride=null;
				SetupListsL.SetInvalid(InvalidType.AutoCodes);
			}
			finally {
				DataValid.EventInvalid-=eventHandler;
			}
			CollectionAssert.AreEqual(new[] { true,false },listArgs.Select(x => x.IsSignalSent).ToArray());
			Assert.IsTrue(listArgs.All(x => !x.OnlyLocal && x.ITypes.Single()==InvalidType.AutoCodes));
		}
		#endregion What windows show
	}
}
