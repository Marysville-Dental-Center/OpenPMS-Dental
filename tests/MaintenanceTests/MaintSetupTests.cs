// Routine maintenance on the OpenPMS API (docs/specs/maintenance-api.md, section 4): one Save of the item window as a plan (MaintSetup) and
// its single save (MaintItems.SaveSetup), the save the API's saveMaintItemSetup replaces when maintenance is routed.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;

namespace MaintenanceTests {
	[TestClass]
	public class MaintSetupTests {
		[TestInitialize]
		public void TestInitialize() {
			TestDb.SetCultureUs();
		}

		private static MaintItem Item(string name="Ultrasonic foil test",bool isHidden=false) {
			return new MaintItem { MaintItemNum=4,ItemName=name,Description="Run a foil strip.",ScheduleType=EnumMaintScheduleType.Interval,IntervalCount=1,
				IntervalUnit=EnumMaintIntervalUnit.Weeks,DateAnchor=new DateTime(2026,11,2),LeadDays=2,IsHidden=isHidden };
		}

		private static List<MaintStep> Steps() {
			return new List<MaintStep> {
				new MaintStep { MaintStepNum=11,Description="Degas the tank",ImageFileName="" },
				new MaintStep { MaintStepNum=12,Description="Compare the foil",ImageFileName="20261204-101500_foil.png" },
			};
		}

		private static List<MaintField> Fields() {
			return new List<MaintField> {
				new MaintField { MaintFieldNum=21,FieldName="Even pattern",FieldType=EnumMaintFieldType.YesNo,FailingAnswer=EnumMaintFailingAnswer.No,Unit="" },
			};
		}

		[TestMethod]
		public void Plan_NewItem_SavesEverything_LoggedAsAdded_ThenHidden() {
			MaintSetupPlan plan=MaintSetup.GetPlan(Item(),null,Steps(),new List<MaintStep>(),Fields(),new List<MaintField>());
			Assert.IsTrue(plan.IsNew);
			Assert.IsTrue(plan.IsStepsChanged);
			Assert.IsTrue(plan.IsFieldsChanged);
			CollectionAssert.AreEqual(new[] { "Maintenance item added: Ultrasonic foil test" },plan.ListLogTexts);
			MaintSetupPlan planHidden=MaintSetup.GetPlan(Item(isHidden:true),null,Steps(),new List<MaintStep>(),Fields(),new List<MaintField>());
			CollectionAssert.AreEqual(new[] { "Maintenance item added: Ultrasonic foil test","Maintenance item hidden: Ultrasonic foil test" },
				planHidden.ListLogTexts);
		}

		[TestMethod]
		public void Plan_NothingChanged_SavesNoList_LogsNothing() {
			MaintSetupPlan plan=MaintSetup.GetPlan(Item(),Item(),Steps(),Steps(),Fields(),Fields());
			Assert.IsFalse(plan.IsNew);
			Assert.IsFalse(plan.IsStepsChanged);
			Assert.IsFalse(plan.IsFieldsChanged);
			Assert.AreEqual(0,plan.ListLogTexts.Count);
		}

		[TestMethod]
		public void Plan_Edit_OneEntryNamingEveryChange_HidingOnItsOwn() {
			MaintItem maintItem=Item("Ultrasonic cleaner foil test",isHidden:true);
			maintItem.LeadDays=3;
			List<MaintStep> listSteps=Steps();
			listSteps.Add(new MaintStep { Description="Log it",ImageFileName="" });
			List<MaintField> listFields=Fields();
			listFields[0].FailingAnswer=EnumMaintFailingAnswer.Yes;
			MaintSetupPlan plan=MaintSetup.GetPlan(maintItem,Item(),listSteps,Steps(),listFields,Fields());
			Assert.IsTrue(plan.IsStepsChanged);
			Assert.IsTrue(plan.IsFieldsChanged);
			CollectionAssert.AreEqual(new[] {
				"Maintenance item edited: Ultrasonic cleaner foil test (name was 'Ultrasonic foil test', lead time was 2, checklist, result fields)",
				"Maintenance item hidden: Ultrasonic cleaner foil test",
			},plan.ListLogTexts);
		}

		[TestMethod]
		public void Plan_OnlyPicturesChanged_NamesThePictures_NotTheChecklist() {
			List<MaintStep> listSteps=Steps();
			listSteps[0].ImageFileName="20261204-111500_tank.png";
			listSteps[1].ImageFileName="";
			MaintSetupPlan plan=MaintSetup.GetPlan(Item(),Item(),listSteps,Steps(),Fields(),Fields());
			Assert.IsTrue(plan.IsStepsChanged,"A changed picture is saved with the steps.");
			Assert.IsFalse(plan.IsFieldsChanged);
			CollectionAssert.AreEqual(new[] { "Maintenance item edited: Ultrasonic foil test (picture added to step 1, picture removed from step 2)" },
				plan.ListLogTexts);
		}

		[TestMethod]
		public void Plan_FieldComparison_CoversEverySetting_NumbersInvariantly() {
			MaintField maintField=new MaintField { MaintFieldNum=3,FieldName="Temperature",FieldType=EnumMaintFieldType.Number,Unit="°C",HasMin=true,ValueMin=132.5,
				HasMax=true,ValueMax=135,IsRequired=true };
			Assert.AreEqual("3|Temperature|Number|°C|True|132.5|True|135|True|No",MaintSetup.DescribeField(maintField));
			TestDb.RunInCulture("de-DE",() => Assert.AreEqual("3|Temperature|Number|°C|True|132.5|True|135|True|No",MaintSetup.DescribeField(maintField)));
			foreach(Action<MaintField> actionChange in new Action<MaintField>[] { x => x.FieldName="T",x => x.FieldType=EnumMaintFieldType.Text,
				x => x.Unit="°F",x => x.HasMin=false,x => x.ValueMin=130,x => x.HasMax=false,x => x.ValueMax=140,x => x.IsRequired=false,
				x => x.FailingAnswer=EnumMaintFailingAnswer.None })
			{
				MaintField maintFieldChanged=maintField.Copy();
				actionChange(maintFieldChanged);
				Assert.IsTrue(MaintSetup.AreFieldsChanged(new List<MaintField> { maintFieldChanged },new List<MaintField> { maintField }));
			}
			Assert.IsTrue(MaintSetup.AreStepsChanged(new List<MaintStep> { Steps()[1],Steps()[0] },Steps()),"Moved.");
		}
	}

	[TestClass]
	public class MaintSetupDbTests {
		[TestInitialize]
		public void TestInitialize() {
			TestDb.ResetOrSkip();
		}

		private static DataTable GetLog() {
			return DataCore.GetTable("SELECT PermType,FKey,LogText FROM securitylog ORDER BY SecurityLogNum");
		}

		[TestMethod]
		public void SaveSetup_NewItem_ThenEdit_SavesTheListsAndOneEntryEach() {
			MaintItem maintItem=new MaintItem { ItemName="Ultrasonic foil test",Description="",ScheduleType=EnumMaintScheduleType.Interval,IntervalCount=1,
				IntervalUnit=EnumMaintIntervalUnit.Weeks,DateAnchor=new DateTime(2026,11,2),LeadDays=2 };
			List<MaintStep> listSteps=new List<MaintStep> { new MaintStep { Description="Degas the tank",ImageFileName="" } };
			List<MaintField> listFields=new List<MaintField> {
				new MaintField { FieldName="Even pattern",FieldType=EnumMaintFieldType.YesNo,FailingAnswer=EnumMaintFailingAnswer.No,Unit="" } };
			long maintItemNum=MaintItems.SaveSetup(MaintSetup.GetPlan(maintItem,null,listSteps,new List<MaintStep>(),listFields,new List<MaintField>()));
			Assert.IsTrue(maintItemNum>0);
			Assert.AreEqual(maintItemNum,maintItem.MaintItemNum);
			Assert.AreEqual("Degas the tank",MaintSteps.GetForItem(maintItemNum).Single().Description);
			Assert.AreEqual(EnumMaintFailingAnswer.No,MaintFields.GetForItem(maintItemNum).Single().FailingAnswer);
			//Edit: a step added, the fields unchanged.
			MaintItem maintItemOld=MaintItems.GetOne(maintItemNum);
			List<MaintStep> listStepsOld=MaintSteps.GetForItem(maintItemNum);
			List<MaintField> listFieldsOld=MaintFields.GetForItem(maintItemNum);
			List<MaintStep> listStepsNew=listStepsOld.Select(x => x.Copy()).ToList();
			listStepsNew.Add(new MaintStep { Description="Log it",ImageFileName="" });
			MaintItems.SaveSetup(MaintSetup.GetPlan(maintItemOld.Copy(),maintItemOld,listStepsNew,listStepsOld,listFieldsOld.Select(x => x.Copy()).ToList(),
				listFieldsOld));
			CollectionAssert.AreEqual(new[] { "Degas the tank","Log it" },MaintSteps.GetForItem(maintItemNum).Select(x => x.Description).ToList());
			Assert.AreEqual(listFieldsOld.Single().MaintFieldNum,MaintFields.GetForItem(maintItemNum).Single().MaintFieldNum,"The fields were not rewritten.");
			DataTable table=GetLog();
			Assert.AreEqual(2,table.Rows.Count);
			Assert.AreEqual(((int)EnumPermType.MaintenanceSetup).ToString(),table.Rows[0]["PermType"].ToString());
			Assert.AreEqual(maintItemNum.ToString(),table.Rows[0]["FKey"].ToString());
			Assert.AreEqual("Maintenance item added: Ultrasonic foil test",table.Rows[0]["LogText"].ToString());
			Assert.AreEqual("Maintenance item edited: Ultrasonic foil test (checklist)",table.Rows[1]["LogText"].ToString());
		}

		///<summary>MAINT-API-1: recording and deleting write their own entries in the business methods (the windows used to), so the API mode,
		///where the API writes them, never writes one twice.</summary>
		[TestMethod]
		public void Insert_And_Delete_WriteTheirOwnAuditEntries() {
			MaintItem maintItem=CrudDbTests.InsertItem("Eyewash station",new DateTime(2026,11,2));
			MaintRecords.Insert(new MaintRecord { MaintItemNum=maintItem.MaintItemNum,DateDone=new DateTime(2026,11,3),DateDue=new DateTime(2026,11,2),Note="" },
				new List<MaintRecordValue>());
			MaintItem maintItemSpare=CrudDbTests.InsertItem("Spare eyewash",new DateTime(2026,11,2));
			DataCore.NonQ("DELETE FROM securitylog WHERE LogText NOT LIKE 'Maintenance recorded%'");
			MaintItems.Delete(maintItemSpare.MaintItemNum);
			DataTable table=GetLog();
			Assert.AreEqual(2,table.Rows.Count);
			Assert.AreEqual(((int)EnumPermType.MaintenanceRecord).ToString(),table.Rows[0]["PermType"].ToString());
			Assert.AreEqual("Maintenance recorded: Eyewash station, done 2026-11-03, due 2026-11-02",table.Rows[0]["LogText"].ToString());
			Assert.AreEqual(((int)EnumPermType.MaintenanceSetup).ToString(),table.Rows[1]["PermType"].ToString());
			Assert.AreEqual(maintItemSpare.MaintItemNum.ToString(),table.Rows[1]["FKey"].ToString());
			Assert.AreEqual("Maintenance item deleted: Spare eyewash",table.Rows[1]["LogText"].ToString());
		}
	}
}
