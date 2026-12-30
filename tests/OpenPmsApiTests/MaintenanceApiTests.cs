// MAINT-API-1: routine maintenance through the OpenPMS API (docs/specs/maintenance-api.md): the program's own business methods with the area
// routed, against the fake API's maintenance part. No database exists in this suite, so any direct database access by a routed method fails: the
// write guard of the design (section 5). Also the adapter's mapping, paging, ETags and the answers it turns into the program's messages.
// Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class MaintenanceApiTests {
		private FakeApiServer _server=null!;
		private ApiTransport _transport=null!;
		private ApiSession _session=null!;
		private FakeMaintenanceApi Fake => _server.Maintenance;

		[TestInitialize]
		public void TestInitialize() {
			_server=ApiTestKit.StartServer();
			_server.ListPartsExtra.Add(FakeMaintenanceApi.MakePart());
			_transport=ApiTestKit.CreateTransport(_server.Address,new List<string>());
			_session=ApiSession.Open(_transport,TimeProvider.System,7,ApiAuthMethod.Password,"WORKSTATION-1",null);
			ApiConnection.ETags.Clear();
			ApiMaintenance.FuncGetSessionOverride=() => _session;
			ApiRouting.FuncIsRoutedOverride=x => x==ApiArea.Maintenance;
		}

		[TestCleanup]
		public void TestCleanup() {
			ApiRouting.FuncIsRoutedOverride=null;
			ApiMaintenance.FuncGetSessionOverride=null;
			ApiConnection.ETags.Clear();
			_transport.Dispose();
			_server.Dispose();
		}

		private static B.MaintItem NewItem(string name) {
			return new B.MaintItem { ItemName=name,Description="Run a foil strip.",ScheduleType=B.EnumMaintScheduleType.Interval,IntervalCount=1,
				IntervalUnit=B.EnumMaintIntervalUnit.Weeks,DateAnchor=new DateTime(2026,11,2),LeadDays=2 };
		}

		///<summary>An item made through the routed setup save, with one step and one Pass/Fail field.</summary>
		private long CreateItem(string name) {
			B.MaintItem maintItem=NewItem(name);
			List<B.MaintStep> listSteps=new List<B.MaintStep> { new B.MaintStep { Description="Degas the tank",ImageFileName="" } };
			List<B.MaintField> listFields=new List<B.MaintField> { new B.MaintField { FieldName="Result",FieldType=B.EnumMaintFieldType.PassFail,Unit="" } };
			return B.MaintItems.SaveSetup(B.MaintSetup.GetPlan(maintItem,null,listSteps,new List<B.MaintStep>(),listFields,new List<B.MaintField>()));
		}

		[TestMethod]
		public void Setup_CreateThenSave_OneRequestEach_NumbersSetBack_TheApiLogs() {
			B.MaintItem maintItem=NewItem("Ultrasonic foil test");
			List<B.MaintStep> listSteps=new List<B.MaintStep> { new B.MaintStep { Description="Degas the tank",ImageFileName="" } };
			List<B.MaintField> listFields=new List<B.MaintField> {
				new B.MaintField { FieldName="Even pattern",FieldType=B.EnumMaintFieldType.YesNo,FailingAnswer=B.EnumMaintFailingAnswer.No,Unit="" } };
			long maintItemNum=B.MaintItems.SaveSetup(B.MaintSetup.GetPlan(maintItem,null,listSteps,new List<B.MaintStep>(),listFields,new List<B.MaintField>()));
			Assert.IsTrue(maintItemNum>0);
			Assert.AreEqual(maintItemNum,maintItem.MaintItemNum);
			Assert.AreNotEqual(0L,listSteps[0].MaintStepNum,"The step's new number is set back.");
			Assert.AreEqual(maintItemNum,listFields[0].MaintItemNum);
			CollectionAssert.AreEqual(new[] { "POST /maintitems/Setup" },Fake.ListRequests.ToList());
			//Edit: read the item (its ETag), add a step, save in one request with If-Match.
			B.MaintItem maintItemOld=B.MaintItems.GetOne(maintItemNum)!;
			List<B.MaintStep> listStepsOld=B.MaintSteps.GetForItem(maintItemNum);
			List<B.MaintField> listFieldsOld=B.MaintFields.GetForItem(maintItemNum);
			Assert.AreEqual(B.EnumMaintFailingAnswer.No,listFieldsOld.Single().FailingAnswer);
			List<B.MaintStep> listStepsNew=listStepsOld.Select(x => x.Copy()).ToList();
			listStepsNew.Add(new B.MaintStep { Description="Log it",ImageFileName="" });
			Fake.ListRequests.Clear();
			B.MaintItems.SaveSetup(B.MaintSetup.GetPlan(maintItemOld.Copy(),maintItemOld,listStepsNew,listStepsOld,listFieldsOld.Select(x => x.Copy()).ToList(),
				listFieldsOld));
			CollectionAssert.AreEqual(new[] { "POST /maintitems/"+maintItemNum+"/Setup" },Fake.ListRequests.ToList());
			CollectionAssert.AreEqual(new[] { "Degas the tank","Log it" },B.MaintSteps.GetForItem(maintItemNum).Select(x => x.Description).ToList());
			Assert.AreEqual(listStepsOld[0].MaintStepNum,Fake.ListSteps.First(x => x.Description=="Degas the tank").MaintStepNum,"Kept by its number.");
			CollectionAssert.AreEqual(new[] { "Maintenance item added: Ultrasonic foil test","Maintenance item edited: Ultrasonic foil test (checklist)" },
				Fake.ListAudit.Select(x => x.text).ToList(),"The API writes the entries, in the program's words; the program writes none.");
		}

		[TestMethod]
		public void Setup_ItemChangedOnAnotherComputer_Is412_NothingSaved() {
			long maintItemNum=CreateItem("Eyewash station");
			B.MaintItem maintItemOld=B.MaintItems.GetOne(maintItemNum)!;
			Fake.ChangeElsewhere(maintItemNum);
			B.MaintItem maintItem=maintItemOld.Copy();
			maintItem.ItemName="Eyewash station, front";
			Assert.Throws<ApiPreconditionFailedException>(() => B.MaintItems.SaveSetup(maintItem,maintItemOld,B.MaintSteps.GetForItem(maintItemNum),
				B.MaintFields.GetForItem(maintItemNum),isStepsChanged:false,isFieldsChanged:false,listLogTexts:new List<string>()));
			Assert.AreEqual("Eyewash station",Fake.DictItems[maintItemNum].ItemName);
		}

		[TestMethod]
		public void Item_UpdateSendsOnlyTheChanges_AndClearsWithNull() {
			long maintItemNum=CreateItem("Spore test");
			B.MaintItem maintItemOld=B.MaintItems.GetOne(maintItemNum)!;
			Fake.DictItems[maintItemNum].UserNumAssigned=12;
			maintItemOld.UserNumAssigned=12;
			B.MaintItem maintItem=maintItemOld.Copy();
			maintItem.IsHidden=true;
			maintItem.UserNumAssigned=0;
			Assert.IsTrue(B.MaintItems.Update(maintItem,maintItemOld));
			string body=Fake.ListBodies.Last(x => x.Item1.StartsWith("PUT ",StringComparison.Ordinal)).Item2;
			StringAssert.Contains(body,"\"IsHidden\":true");
			StringAssert.Contains(body,"\"UserNumAssigned\":null");
			Assert.IsFalse(body.Contains("ItemName"),"Unchanged fields are not sent: "+body);
			Assert.IsTrue(Fake.DictItems[maintItemNum].IsHidden);
			Assert.AreEqual(0L,Fake.DictItems[maintItemNum].UserNumAssigned);
		}

		[TestMethod]
		public void Record_FlaggedWithoutCorrectiveActions_RefusedBeforeSending_ThenRecorded_TheApiLogs() {
			long maintItemNum=CreateItem("Autoclave spore test");
			B.MaintField maintField=B.MaintFields.GetForItem(maintItemNum).Single();
			B.MaintRecordValue valueFail=B.MaintValues.CreateFieldValue(maintField,B.MaintValues.VALUE_FALSE);
			Assert.IsTrue(valueFail.IsFlagged);
			B.MaintRecord maintRecord=new B.MaintRecord { MaintItemNum=maintItemNum,DateDone=new DateTime(2026,12,3),DateDue=new DateTime(2026,12,2),Note="" };
			Fake.ListRequests.Clear();
			Assert.Throws<ApplicationException>(() => B.MaintRecords.Insert(maintRecord,new List<B.MaintRecordValue> { valueFail }));
			Assert.AreEqual(0,Fake.ListRequests.Count,"Refused by the program before the request.");
			maintRecord.CorrectiveActions="Ran the cycle again";
			long maintRecordNum=B.MaintRecords.Insert(maintRecord,new List<B.MaintRecordValue> { valueFail });
			Assert.AreEqual(maintRecordNum,maintRecord.MaintRecordNum);
			Assert.IsTrue(maintRecord.IsFlagged);
			Assert.AreEqual(7L,maintRecord.UserNum,"The API records the signed-in user.");
			Assert.AreEqual("Maintenance recorded: Autoclave spore test, done 2026-12-03, due 2026-12-02, flagged, corrective actions recorded",
				Fake.ListAudit.Last().text);
			B.MaintRecord maintRecordRead=B.MaintRecords.GetForItems(new List<long> { maintItemNum }).Single();
			Assert.AreEqual(new DateTime(2026,12,2),maintRecordRead.DateDue);
			Assert.AreEqual(B.MaintValues.VALUE_FALSE,B.MaintRecordValues.GetForRecord(maintRecordNum).Single().ValueText);
			Assert.AreEqual(1,B.MaintRecordValues.GetForRecords(new List<long> { maintRecordNum }).Count);
			Assert.AreEqual(1,B.MaintRecords.GetForDateRange(new DateTime(2026,12,1),new DateTime(2026,12,31),maintItemNum).Count);
			Assert.AreEqual(0,B.MaintRecords.GetForDateRange(new DateTime(2026,11,1),new DateTime(2026,11,30),maintItemNum).Count);
		}

		///<summary>As the program's own save stores them: the boxes of the windows end a line with "\n" only.</summary>
		[TestMethod]
		public void TextsOfSeveralLines_AreStoredWithTheProgramsLineEnds() {
			long maintItemNum=CreateItem("Autoclave spore test");
			B.MaintItem maintItemOld=B.MaintItems.GetOne(maintItemNum);
			B.MaintItem maintItem=maintItemOld.Copy();
			maintItem.Description="Weekly\nby the assistant";
			Assert.IsTrue(B.MaintItems.Update(maintItem,maintItemOld));
			Assert.AreEqual("Weekly\r\nby the assistant",Fake.DictItems[maintItemNum].Description);
			B.MaintField maintField=B.MaintFields.GetForItem(maintItemNum).Single();
			B.MaintRecord maintRecord=new B.MaintRecord { MaintItemNum=maintItemNum,DateDone=new DateTime(2026,12,3),DateDue=new DateTime(2026,12,2),Note="Two loads\ndone again",
				CorrectiveActions="Ran the cycle again\nand called" };
			long maintRecordNum=B.MaintRecords.Insert(maintRecord,new List<B.MaintRecordValue> { B.MaintValues.CreateFieldValue(maintField,B.MaintValues.VALUE_FALSE) });
			B.MaintRecord maintRecordRead=B.MaintRecords.GetForItems(new List<long> { maintItemNum }).Single();
			Assert.AreEqual("Two loads\r\ndone again",maintRecordRead.Note);
			Assert.AreEqual("Ran the cycle again\r\nand called",maintRecordRead.CorrectiveActions);
			B.Userod userod=new B.Userod { UserNum=maintRecordRead.UserNum };
			ApiMaintenance.CorrectRecord(maintRecordNum,"Read\nagain",B.MaintRecordValues.GetForRecord(maintRecordNum),"Ran it\nonce more",userod,false);
			maintRecordRead=B.MaintRecords.GetForItems(new List<long> { maintItemNum }).Single();
			Assert.AreEqual("Read\r\nagain",maintRecordRead.Note);
			Assert.AreEqual("Ran it\r\nonce more",maintRecordRead.CorrectiveActions);
		}

		[TestMethod]
		public void Correct_ByTheRecorder_SendsEveryLine_ReturnsTheProgramsText_OthersRefused() {
			long maintItemNum=CreateItem("Autoclave spore test");
			B.MaintField maintField=B.MaintFields.GetForItem(maintItemNum).Single();
			B.MaintRecord maintRecord=new B.MaintRecord { MaintItemNum=maintItemNum,DateDone=new DateTime(2026,12,3),DateDue=new DateTime(2026,12,2),Note="" };
			long maintRecordNum=B.MaintRecords.Insert(maintRecord,new List<B.MaintRecordValue> { B.MaintValues.CreateFieldValue(maintField,B.MaintValues.VALUE_TRUE) });
			B.MaintRecordValue maintRecordValue=B.MaintRecordValues.GetForRecord(maintRecordNum).Single();
			maintRecordValue.ValueText=B.MaintValues.VALUE_FALSE;//Fail.
			B.Userod userodRecorder=new B.Userod { UserNum=7,UserName="Example Assistant" };
			B.Userod userodOther=new B.Userod { UserNum=8,UserName="Example Front" };
			Assert.Throws<ApplicationException>(() => ApiMaintenance.CorrectRecord(maintRecordNum,"",new List<B.MaintRecordValue> { maintRecordValue },
				"Ran it again",userodOther,hasMaintenanceSetup:false));
			string text=ApiMaintenance.CorrectRecord(maintRecordNum,"Re-read the strip",new List<B.MaintRecordValue> { maintRecordValue },"Ran it again",
				userodRecorder,hasMaintenanceSetup:false);
			StringAssert.StartsWith(text,"Maintenance completion corrected: Autoclave spore test, done 2026-12-03");
			StringAssert.Contains(text,"now flagged");
			Assert.IsTrue(Fake.ListRecords.Single().IsFlagged);
			Assert.AreEqual("Re-read the strip",Fake.ListRecords.Single().Note);
			Assert.AreEqual("",ApiMaintenance.CorrectRecord(maintRecordNum,"Re-read the strip",B.MaintRecordValues.GetForRecord(maintRecordNum),null,userodRecorder,false),
				"Nothing changed: nothing sent.");
		}

		[TestMethod]
		public void Delete_WithACompletion_IsThePrograms409Message_ElseDeleted_TheApiLogs() {
			long maintItemNum=CreateItem("Eyewash station");
			long maintItemNumSpare=CreateItem("Spare eyewash");
			B.MaintRecords.Insert(new B.MaintRecord { MaintItemNum=maintItemNum,DateDone=new DateTime(2026,12,3),Note="" },
				new List<B.MaintRecordValue> { B.MaintValues.CreateFieldValue(B.MaintFields.GetForItem(maintItemNum).Single(),B.MaintValues.VALUE_TRUE) });
			Assert.IsTrue(B.MaintItems.HasRecords(maintItemNum));
			Assert.IsFalse(B.MaintItems.HasRecords(maintItemNumSpare));
			ApplicationException ex=Assert.Throws<ApplicationException>(() => B.MaintItems.Delete(maintItemNum));
			Assert.AreEqual("This item has recorded completions. Hide it instead, so its history is kept.",ex.Message);
			B.MaintItems.Delete(maintItemNumSpare);
			Assert.IsFalse(Fake.DictItems.ContainsKey(maintItemNumSpare));
			Assert.AreEqual(0,Fake.ListSteps.Count(x => x.MaintItemNum==maintItemNumSpare));
			Assert.AreEqual("Maintenance item deleted: Spare eyewash",Fake.ListAudit.Last().text);
			Assert.IsNull(B.MaintItems.GetOne(maintItemNumSpare));
		}

		[TestMethod]
		public void GetAll_ReadsEveryPage_SortedByName_HiddenOnlyWhenAsked() {
			for(int i=0;i<130;i++) {
				long num=Fake.NextNum();
				Fake.DictItems[num]=new B.MaintItem { MaintItemNum=num,ItemName="Item "+(129-i).ToString("000",System.Globalization.CultureInfo.InvariantCulture),
					Description="",IsHidden=i==0 };
				Fake.DictItemVersions[num]=1;
			}
			List<B.MaintItem> listAll=B.MaintItems.GetAll(includeHidden:true);
			Assert.AreEqual(130,listAll.Count);
			Assert.AreEqual("Item 000",listAll[0].ItemName);
			Assert.AreEqual(2,Fake.ListRequests.Count(x => x.StartsWith("GET /maintitems?",StringComparison.Ordinal)),"Two pages of 100.");
			Assert.AreEqual(129,B.MaintItems.GetAll(includeHidden:false).Count);
		}

		[TestMethod]
		public void WorkDays_TheSettingWithItsETag_AndTheCalendarRange() {
			Fake.ListScheduledDays.Add(new DateOnly(2026,12,5));
			Fake.ListHolidays.Add(new DateOnly(2026,12,25));
			Assert.AreEqual(62,B.MaintWorkDays.GetWeekdays());
			B.MaintWorkDays.SaveWeekdays(126);
			Assert.AreEqual(126,Fake.Weekdays);
			Assert.AreEqual("Maintenance work days changed: Mon, Tue, Wed, Thu, Fri to Mon, Tue, Wed, Thu, Fri, Sat",Fake.ListAudit.Last().text);
			Fake.WeekdaysVersion++;//Saved on another computer.
			Assert.Throws<ApiPreconditionFailedException>(() => B.MaintWorkDays.SaveWeekdays(62));
			B.MaintWorkCalendar maintWorkCalendar=B.MaintWorkDays.GetCalendar(new DateTime(2026,12,4));
			Assert.IsTrue(Fake.ListRequests.Any(x => x=="GET /maintitems/WorkDays?DateFrom=2025-10-30&DateTo=2029-02-11"),
				string.Join("\n",Fake.ListRequests));
			Assert.IsTrue(maintWorkCalendar.IsWorkDay(new DateTime(2026,12,5)),"A scheduled Saturday.");
			Assert.IsFalse(maintWorkCalendar.IsWorkDay(new DateTime(2026,12,25)),"A holiday.");
		}

		///<summary>READS-SETUP: the board from one call shows the same rows as from every item, completion and work day.</summary>
		[TestMethod]
		public void Board_OneCall_ShowsTheSameRows() {
			B.MaintItem Item(long num,B.EnumMaintScheduleType enumMaintScheduleType,bool isHidden=false) => new B.MaintItem { MaintItemNum=num,ItemName="Item "+num,ScheduleType=enumMaintScheduleType,
				IntervalCount=1,IntervalUnit=B.EnumMaintIntervalUnit.Months,DateAnchor=new DateTime(2026,9,1),EquipmentNum=num==1 ? 5 : 0,IsHidden=isHidden };
			B.MaintRecord Record(long num,long maintItemNum,DateTime dateDue,DateTime dateDone) => new B.MaintRecord { MaintRecordNum=num,MaintItemNum=maintItemNum,DateDue=dateDue,DateDone=dateDone };
			foreach(B.MaintItem maintItem in new[] { Item(1,B.EnumMaintScheduleType.Interval),Item(2,B.EnumMaintScheduleType.AfterCompletion),Item(3,B.EnumMaintScheduleType.Interval,isHidden:true),
				Item(4,B.EnumMaintScheduleType.Interval) })
			{
				Fake.DictItems[maintItem.MaintItemNum]=maintItem;
				Fake.DictItemVersions[maintItem.MaintItemNum]=1;
			}
			//Item 1 was done early for January, and since then once more for a due date that lies before: the earlier completion covers the later day.
			Fake.ListRecords.Add(Record(11,1,new DateTime(2027,1,1),new DateTime(2026,11,20)));
			Fake.ListRecords.Add(Record(12,1,new DateTime(2026,12,1),new DateTime(2026,12,2)));
			Fake.ListRecords.Add(Record(13,2,new DateTime(2026,10,1),new DateTime(2026,10,5)));
			Fake.ListRecords.Add(Record(14,2,new DateTime(2026,11,5),new DateTime(2026,10,5)));
			Fake.ListHolidays.Add(new DateOnly(2027,2,1));
			string Show(List<B.MaintItem> listMaintItems,List<B.MaintRecord> listMaintRecords,B.MaintWorkCalendar maintWorkCalendar) => string.Join("\n",
				B.MaintBoard.GetRows(listMaintItems,listMaintRecords,new DateTime(2026,12,4),maintWorkCalendar)
				.Select(x => x.MaintItem.MaintItemNum+" "+x.MaintItem.ItemName+" "+x.Status+" "+x.DateDue.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" "+x.IsNoWorkDay+" "+(x.MaintRecordLast?.MaintRecordNum??0)));
			List<B.MaintItem> listMaintItemsAll=B.MaintItems.GetAll(includeHidden:true);
			string expected=Show(listMaintItemsAll,B.MaintRecords.GetForItems(listMaintItemsAll.Select(x => x.MaintItemNum).ToList()),B.MaintWorkDays.GetCalendar(new DateTime(2026,12,4)));
			StringAssert.Contains(expected,"1 Item 1 ");
			Fake.ListRequests.Clear();
			(DateTime dateToday,B.MaintWorkCalendar maintWorkCalendar,List<B.MaintItem> listMaintItems,List<B.MaintRecord> listMaintRecords,List<B.Equipment> listEquipments)=ApiMaintenance.GetBoard();
			Assert.AreEqual(expected,Show(listMaintItems,listMaintRecords,maintWorkCalendar));
			Assert.AreEqual(new DateTime(2026,12,4),dateToday);
			Assert.AreEqual("5 Sample sterilizer S1",listEquipments.Select(x => x.EquipmentNum+" "+x.Description+" "+x.SerialNumber).Single());
			Assert.AreEqual("GET /maintitems/Board",string.Join("|",Fake.ListRequests));
		}

		///<summary>READS-SETUP: Edit Maintenance Item opens with one answer in place of four. What it shows and the state that its save names are of the same moment.</summary>
		[TestMethod]
		public void Item_OneCall_HasTheSameStepsFieldsAndDueDate_AndTheStateForTheSave() {
			long maintItemNum=CreateItem("Spore test");
			CreateItem("Another");
			//An earlier completion covers a later day than the last one.
			Fake.ListRecords.Add(new B.MaintRecord { MaintRecordNum=11,MaintItemNum=maintItemNum,DateDue=new DateTime(2027,1,4),DateDone=new DateTime(2026,11,20) });
			Fake.ListRecords.Add(new B.MaintRecord { MaintRecordNum=12,MaintItemNum=maintItemNum,DateDue=new DateTime(2026,12,1),DateDone=new DateTime(2026,12,2) });
			string Show(B.MaintItem maintItem,B.MaintItemWindowData maintItemWindowData) => string.Join(",",maintItemWindowData.ListMaintSteps.Select(x => x.MaintStepNum+" "+x.Description))+"|"
				+string.Join(",",maintItemWindowData.ListMaintFields.Select(x => x.MaintFieldNum+" "+x.FieldName+" "+x.FieldType))+"|"
				+B.MaintSchedules.GetDueDate(maintItem,maintItemWindowData.ListMaintRecords,B.MaintWorkDays.GetCalendar(new DateTime(2026,12,4))).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
			B.MaintItem maintItemRead=B.MaintItems.GetOne(maintItemNum)!;
			B.MaintItemWindowData maintItemWindowDataLists=B.MaintItems.GetForWindow(maintItemNum);
			Assert.IsNull(maintItemWindowDataLists.MaintItem);
			string expected=Show(maintItemRead,maintItemWindowDataLists);
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.Maintenance;
			try {
				Fake.ChangeElsewhere(maintItemNum);//since the board was read
				Fake.DictItems[maintItemNum].Description="Changed on another computer";
				Fake.ListRequests.Clear();
				B.MaintItemWindowData maintItemWindowData=B.MaintItems.GetForWindow(maintItemNum);
				Assert.AreEqual("GET /maintitems/"+maintItemNum+"/Whole",string.Join("|",Fake.ListRequests));
				Assert.AreEqual(expected,Show(maintItemWindowData.MaintItem,maintItemWindowData));
				Assert.AreEqual("Changed on another computer",maintItemWindowData.MaintItem.Description,"The window shows what is stored now, so its save takes nothing back.");
				B.MaintItem maintItemNew=maintItemWindowData.MaintItem.Copy();
				maintItemNew.LeadDays=5;
				B.MaintItems.SaveSetup(maintItemNew,maintItemWindowData.MaintItem,maintItemWindowData.ListMaintSteps,maintItemWindowData.ListMaintFields,isStepsChanged:false,isFieldsChanged:false,listLogTexts:new List<string>());
				Assert.AreEqual("5 Changed on another computer",Fake.DictItems[maintItemNum].LeadDays+" "+Fake.DictItems[maintItemNum].Description);
				Fake.DictItems.Remove(maintItemNum);
				Assert.IsNull(B.MaintItems.GetForWindow(maintItemNum),"Deleted on another computer: the window says so.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void Mapping_SentinelsAndEnums_RoundTrip() {
			Assert.IsNull(ApiMaintenance.ToDate(DateTime.MinValue));
			Assert.IsNull(ApiMaintenance.ToDate(new DateTime(1880,1,1).AddDays(-1)));
			Assert.AreEqual(DateTime.MinValue,ApiMaintenance.FromDate(null));
			Assert.AreEqual(new DateOnly(2026,12,4),ApiMaintenance.ToDate(new DateTime(2026,12,4,15,30,0)));
			B.MaintItem maintItem=NewItem("Compressor drain");
			maintItem.MaintItemNum=4;
			maintItem.EquipmentNum=0;
			maintItem.UserGroupNumAssigned=3;
			B.MaintItem maintItemBack=ApiMaintenance.FromApi(FakeMaintenanceApi.ToApi(maintItem));
			foreach(System.Reflection.FieldInfo fieldInfo in typeof(B.MaintItem).GetFields().Where(x => x.Name!="SecDateTEntry")) {
				Assert.AreEqual(fieldInfo.GetValue(maintItem),fieldInfo.GetValue(maintItemBack),fieldInfo.Name);
			}
			Assert.Throws<ApiException>(() => ApiMaintenance.ParseEnum<B.EnumMaintFieldType>("Colour","type"),
				"A value this build does not know is refused, never guessed.");
		}
	}
}
