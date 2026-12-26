// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md): while the setup lists still go to the practice database, the classes their windows now save through
// (ProcButtonEdit, AutoCodeEdit, MountDefEdit, PatFieldDefEdit, the moves) write what those windows wrote. On this run's scratch database (ScratchDb)
// with made-up rows; what they do once routed is SetupLists2Tests' (OpenPmsApiTests).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api.SetupLists;
using OpenPmsDentalBusiness.VendorDirect;

namespace ODOPTSTests {
	[TestClass]
	public class SetupListsDirectTests {
		[TestInitialize]
		public void TestInitialize() {
			ScratchDb.Begin();
			Assert.IsFalse(SetupListsApi.IsOn());
		}

		///<summary>The rows a query finds, "a,b|a,b".</summary>
		private static string Read(string command) {
			return string.Join("|",DataCore.GetTable(command).Rows.Cast<DataRow>().Select(x => string.Join(",",x.ItemArray)));
		}

		[TestMethod]
		public void AutoCode_ItemsAndConditions_AtOnce_TheRowAtSave() {
			AutoCode autoCode=new AutoCode { Description=SetupBugKit.NewName("Synthetic ") };
			AutoCodes.Insert(autoCode);
			AutoCodeEdit autoCodeEdit=new AutoCodeEdit(autoCode);
			Assert.IsFalse(autoCodeEdit.IsInMemory);
			AutoCodeItem autoCodeItem=new AutoCodeItem { AutoCodeNum=autoCode.AutoCodeNum,CodeNum=900001 };
			autoCodeEdit.SaveItem(autoCodeItem,new[] { AutoCondition.Anterior,AutoCondition.One_Surf });
			string command="SELECT CodeNum,(SELECT GROUP_CONCAT(Cond ORDER BY Cond) FROM autocodecond WHERE autocodecond.AutoCodeItemNum=autocodeitem.AutoCodeItemNum) "
				+"FROM autocodeitem WHERE AutoCodeNum="+POut.Long(autoCode.AutoCodeNum);
			Assert.AreEqual("900001,"+string.Join(",",new[] { (int)AutoCondition.Anterior,(int)AutoCondition.One_Surf }.OrderBy(x => x)),Read(command));
			autoCodeItem.CodeNum=900002;
			autoCodeEdit.SaveItem(autoCodeItem,new[] { AutoCondition.Posterior });
			Assert.AreEqual("900002,"+(int)AutoCondition.Posterior,Read(command));
			CollectionAssert.AreEqual(new[] { AutoCondition.Posterior },autoCodeEdit.GetItems().Single().ListConditions.Select(x => x.Cond).ToArray());
			autoCode.LessIntrusive=true;
			autoCodeEdit.Save();
			Assert.AreEqual("1",Read("SELECT LessIntrusive FROM autocode WHERE AutoCodeNum="+POut.Long(autoCode.AutoCodeNum)));
			autoCodeEdit.DeleteItem(autoCodeItem);
			Assert.AreEqual("",Read(command));
			Assert.AreEqual("0",Read("SELECT COUNT(*) FROM autocodecond WHERE AutoCodeItemNum="+POut.Long(autoCodeItem.AutoCodeItemNum)));
		}

		[TestMethod]
		public void ProcButton_ItsItemsAndVisits_AndTheMoveInItsCategory() {
			long category=900010;
			ProcButtons.RefreshCache();
			int place=ListOrder.GetNext(ProcButtons.GetDeepCopy().Select(x => x.ItemOrder));
			List<ProcButton> listProcButtons=new List<ProcButton>();
			for(int i=0;i<2;i++) {
				ProcButton procButton=new ProcButton { Description="Synthetic "+i,Category=category,ButtonImage="",IsMultiVisit=true };
				new ProcButtonEdit(procButton,new ProcButtonCodeVisit[0],new long[0]).Save(
					new List<ProcButtonCodeVisit> { new ProcButtonCodeVisit { CodeNum=900001 },new ProcButtonCodeVisit { CodeNum=900002,Visit=2 } },new List<long> { 900003 });
				ProcButtons.RefreshCache();
				listProcButtons.Add(procButton);
			}
			Assert.AreEqual(place+","+(place+1),listProcButtons[0].ItemOrder+","+listProcButtons[1].ItemOrder,"A new button goes last.");
			string command="SELECT CodeNum,AutoCodeNum,ItemOrder FROM procbuttonitem WHERE ProcButtonNum="+POut.Long(listProcButtons[0].ProcButtonNum)+" ORDER BY AutoCodeNum,ItemOrder";
			Assert.AreEqual("900001,0,1|900002,0,2|0,900003,1",Read(command));
			CollectionAssert.AreEqual(new[] { 0,2 },ProcButtonItemVisits.GetCodeVisitsForButton(listProcButtons[0].ProcButtonNum).Select(x => x.Visit).ToArray());
			ProcButtons.Move(ProcButtons.GetForCat(category),1,isUp:true);
			ProcButtons.RefreshCache();
			CollectionAssert.AreEqual(new[] { listProcButtons[1].ProcButtonNum,listProcButtons[0].ProcButtonNum },
				ProcButtons.GetForCat(category).Select(x => x.ProcButtonNum).ToArray());
			foreach(ProcButton procButton in listProcButtons) {
				ProcButtons.Delete(procButton);
			}
			Assert.AreEqual("",Read(command));
		}

		[TestMethod]
		public void MountLayout_SlotsAndGuides_AtOnce_AndTheTypeOfTheMountAtSave() {
			MountDef mountDef=new MountDef { Description=SetupBugKit.NewName("Synthetic "),Width=100,Height=50,ScaleValue="" };
			MountDefs.Insert(mountDef);
			MountDefEdit mountDefEdit=new MountDefEdit(mountDef);
			MountItemDef[] arrayMountItemDefs=Enumerable.Range(1,2).Select(x => new MountItemDef { MountDefNum=mountDef.MountDefNum,ItemOrder=x,Width=50,Height=50,
				ToothNumbers="",TextShowing="" }).ToArray();
			foreach(MountItemDef mountItemDef in arrayMountItemDefs) {
				mountDefEdit.InsertItem(mountItemDef);
			}
			mountDefEdit.UpsertGuide(new MountItemDefGuide { MountItemDefNum=arrayMountItemDefs[0].MountItemDefNum,GuideLabel="Front",SlotKind=MountSlotKind.Extraoral });
			Assert.IsTrue(mountDefEdit.IsPhotoMount());
			Assert.IsTrue(mountDefEdit.IsMixedMount());
			mountDef.Width=200;
			mountDefEdit.Save(isPhotoMount:true);
			Assert.IsFalse(mountDefEdit.IsMixedMount(),"Every slot follows the mount.");
			Assert.AreEqual("Front",mountDefEdit.GetGuide(arrayMountItemDefs[0].MountItemDefNum)!.GuideLabel);
			mountDefEdit.Save(isPhotoMount:false);
			Assert.IsFalse(mountDefEdit.IsPhotoMount());
			Assert.AreEqual("200",Read("SELECT Width FROM mountdef WHERE MountDefNum="+POut.Long(mountDef.MountDefNum)));
			mountDefEdit.DeleteItem(arrayMountItemDefs[0]);
			Assert.AreEqual(1,mountDefEdit.GetItems().Count);
			mountDefEdit.DeleteAllItems();
			Assert.AreEqual(0,mountDefEdit.GetItems().Count);
			MountDefs.Delete(mountDef.MountDefNum);
		}

		[TestMethod]
		public void PatientField_ANewNameGoesToThePatients_AndTwoItemsBecomeOne() {
			string fieldName=SetupBugKit.NewName("Synthetic ");
			PatFieldDef patFieldDef=new PatFieldDef { FieldName=fieldName,FieldType=PatFieldType.PickList,PickList="" };
			PatFieldDefs.Insert(patFieldDef);
			PatFieldDefs.RefreshCache();
			PatFieldPickItems.RefreshCache();
			PatFieldDefEdit patFieldDefEdit=new PatFieldDefEdit(patFieldDef);
			List<PatFieldPickItem> listPickItems=new[] { "Red","Blue" }.Select((x,i) => new PatFieldPickItem { PatFieldDefNum=patFieldDef.PatFieldDefNum,ItemOrder=i }).ToList();
			patFieldDefEdit.SaveItem(listPickItems[0],"Red","R",false);
			patFieldDefEdit.SaveItem(listPickItems[1],"Blue","B",false);
			PatFields.Insert(new PatField { PatNum=900001,FieldName=fieldName,FieldValue="Red" });
			PatFields.Insert(new PatField { PatNum=900002,FieldName=fieldName,FieldValue="Blue" });
			patFieldDefEdit.SaveItem(listPickItems[1],"Navy","N",false);
			CollectionAssert.AreEqual(new long[] { 900002 },patFieldDefEdit.GetPatNumsUsing(listPickItems[1]));
			Assert.AreEqual("",patFieldDefEdit.GetMergeProblem(listPickItems[0],listPickItems[1]));
			patFieldDefEdit.Merge(listPickItems[0],listPickItems[1]);
			PatFieldPickItems.RefreshCache();
			Assert.AreEqual("Red/Navy",patFieldDefEdit.GetItems().Single().Name);
			patFieldDef.FieldName=fieldName+"x";
			patFieldDefEdit.Save(fieldName);
			Assert.AreEqual("900001,Red/Navy|900002,Red/Navy",Read("SELECT PatNum,FieldValue FROM patfield WHERE FieldName='"+POut.String(fieldName+"x")+"' ORDER BY PatNum"));
			DataCore.NonQ("DELETE FROM patfield WHERE FieldName='"+POut.String(fieldName+"x")+"'");
			PatFieldDefs.RefreshCache();
		}

		[TestMethod]
		public void AnHL7DefinitionsCopy_HasEveryPart() {
			HL7Def hL7Def=HL7Defs.GetDeepInternalList()[0];
			hL7Def.IsInternal=false;
			hL7Def.IsEnabled=false;
			int countFields=hL7Def.hl7DefMessages.Sum(x => x.ListHL7DefSegments.Sum(y => y.hl7DefFields.Count));
			long hL7DefNum=HL7Defs.InsertDeep(hL7Def);
			Assert.AreEqual(hL7Def.hl7DefMessages.Count+","+hL7Def.hl7DefMessages.Sum(x => x.ListHL7DefSegments.Count)+","+countFields,
				Read("SELECT COUNT(DISTINCT m.HL7DefMessageNum),COUNT(DISTINCT s.HL7DefSegmentNum),COUNT(f.HL7DefFieldNum) FROM hl7defmessage m "
					+"INNER JOIN hl7defsegment s ON s.HL7DefMessageNum=m.HL7DefMessageNum LEFT JOIN hl7deffield f ON f.HL7DefSegmentNum=s.HL7DefSegmentNum "
					+"WHERE m.HL7DefNum="+POut.Long(hL7DefNum)));
			HL7Defs.Delete(hL7DefNum);
		}

		[TestMethod]
		public void AProgramLinksSave_IsTheWritersOwn_AndEachLogLineIsWritten() {
			OpenPmsDentalBusiness.Program program=new OpenPmsDentalBusiness.Program { ProgName="",ProgDesc=SetupBugKit.NewName("Synthetic "),Path="viewer.exe" };
			int countLogged=0;
			ProgramLinkSave.Run(program,() => {
				Programs.Insert(program);
				ToolButItems.Insert(new ToolButItem { ProgramNum=program.ProgramNum,ButtonText="View",ToolBar=EnumToolBar.ChartModule });
				VendorCredentials.WriteSetting(program.ProgramNum,"Server",0,"one");
				ProgramLinkSave.Log(() => countLogged++,isWrittenByApi:true);
			});
			Assert.AreEqual(1,countLogged);
			ProgramProperties.RefreshCache();
			Assert.AreEqual(1,ProgramProperties.SetProperty(program.ProgramNum,"Server","two"));
			Assert.AreEqual("viewer.exe,two,View",Read("SELECT Path,PropertyValue,ButtonText FROM program INNER JOIN programproperty USING(ProgramNum) "
				+"INNER JOIN toolbutitem USING(ProgramNum) WHERE program.ProgramNum="+POut.Long(program.ProgramNum)));
			Programs.Delete(program);
			Assert.AreEqual("0",Read("SELECT COUNT(*) FROM program WHERE ProgramNum="+POut.Long(program.ProgramNum)));
			Programs.RefreshCache();
			ProgramProperties.RefreshCache();
			ToolButItems.RefreshCache();
		}
	}
}
