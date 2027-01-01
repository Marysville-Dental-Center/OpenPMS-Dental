// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 4): the records of the setup lists that are saved whole: auto codes, procedure buttons,
// prescription templates, mount layouts, patient fields and HL7 definitions (SetupLists2Tests.cs says how the tests run).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDental;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.SetupLists;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	public partial class SetupLists2Tests {
		#region Auto codes
		private static B.AutoCodeItem MakeItem(long key,long codeNum,params AutoCondition[] arrayConditions) {
			return new B.AutoCodeItem { AutoCodeItemNum=key,CodeNum=codeNum,ListConditions=arrayConditions.Select(x => new AutoCodeCond { Cond=x }).ToList() };
		}

		[TestMethod]
		public void AutoCode_New_ItsItemsAndConditionsInOneRequest() {
			B.AutoCode autoCode=new B.AutoCode { Description="Root Canal" };
			AutoCodeEdit autoCodeEdit=new AutoCodeEdit(autoCode,new List<B.AutoCodeItem>());
			autoCodeEdit.SaveItem(new B.AutoCodeItem { CodeNum=3310 },new[] { AutoCondition.Anterior });
			autoCodeEdit.SaveItem(new B.AutoCodeItem { CodeNum=3320 },new[] { AutoCondition.Premolar });
			B.AutoCodeItem autoCodeItem=new B.AutoCodeItem { CodeNum=1 };
			autoCodeEdit.SaveItem(autoCodeItem,new[] { AutoCondition.Molar });
			autoCodeItem.CodeNum=3330;
			autoCodeEdit.SaveItem(autoCodeItem,new[] { AutoCondition.Molar });
			Assert.AreEqual(3,autoCodeEdit.GetItems().Count);
			Assert.AreEqual(0,TakeRequests().Count,"Nothing is saved while the window is open.");
			autoCodeEdit.Save();
			JsonObject jsonObject=GetBodySent();
			Assert.IsNull(jsonObject["AutoCodeNum"]);
			Assert.AreEqual("3310;3320;3330",Texts(jsonObject["Items"],"CodeNum"));
			Assert.AreEqual("null;null;null",Texts(jsonObject["Items"],"AutoCodeItemNum"));
			Assert.AreEqual("[\"Molar\"]",jsonObject["Items"]![2]!["Conditions"]!.ToJsonString());
			CollectionAssert.AreEqual(new[] { "POST /autocodes/Save" },TakeRequests());
			Assert.IsNotNull(Fake.Get("autocodes",autoCode.AutoCodeNum),"The new key is put into the row.");
		}

		///<summary>An auto code of two items the API has, being edited.</summary>
		private AutoCodeEdit OpenAutoCode(out B.AutoCode autoCode) {
			autoCode=new B.AutoCode { Description="Denture" };
			AutoCodeEdit autoCodeEditNew=new AutoCodeEdit(autoCode,new List<B.AutoCodeItem>());
			autoCodeEditNew.SaveItem(new B.AutoCodeItem { CodeNum=5110 },new[] { AutoCondition.Maxillary });
			autoCodeEditNew.SaveItem(new B.AutoCodeItem { CodeNum=5120 },new[] { AutoCondition.Mandibular });
			autoCodeEditNew.Save();
			TakeRequests();
			JsonArray jsonArray=Fake.Get("autocodes",autoCode.AutoCodeNum)!["Items"]!.AsArray();
			return new AutoCodeEdit(autoCode,new List<B.AutoCodeItem> { MakeItem((long)jsonArray[0]!["AutoCodeItemNum"]!,5110,AutoCondition.Maxillary),
				MakeItem((long)jsonArray[1]!["AutoCodeItemNum"]!,5120,AutoCondition.Mandibular) });
		}

		[TestMethod]
		public void AutoCode_Changed_KeepsTheKeysOfItsItems_AndNothingChangedSendsNothing() {
			AutoCodeEdit autoCodeEdit=OpenAutoCode(out B.AutoCode autoCode);
			autoCodeEdit.Save();
			Assert.AreEqual(0,TakeRequests().Count);
			List<B.AutoCodeItem> listItems=autoCodeEdit.GetItems().ToList();
			autoCodeEdit.DeleteItem(listItems[1]);
			autoCodeEdit.SaveItem(new B.AutoCodeItem { CodeNum=5140 },new[] { AutoCondition.Mandibular });
			autoCodeEdit.Save();
			JsonObject jsonObject=GetBodySent();
			Assert.AreEqual(listItems[0].AutoCodeItemNum+";null",Texts(jsonObject["Items"],"AutoCodeItemNum"));
			Assert.AreNotEqual("",_server.GetRequests().Last().GetHeader("If-Match"));
			CollectionAssert.AreEqual(new[] { "GET /autocodes/"+autoCode.AutoCodeNum+"/Whole","POST /autocodes/Save" },TakeRequests());
		}

		[TestMethod]
		public void AutoCode_ChangedElsewhere_NothingSent_AndTheNextTryIsRefusedToo() {
			AutoCodeEdit autoCodeEdit=OpenAutoCode(out B.AutoCode autoCode);
			Fake.ChangeElsewhere("autocodes",autoCode.AutoCodeNum,"LessIntrusive",true);
			autoCode.Description="Dentures";
			for(int i=0;i<2;i++) {
				ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => autoCodeEdit.Save());
				Assert.AreEqual("This auto code was changed on another computer. Close it and open it again to see the change.",ex.Message);
				CollectionAssert.AreEqual(new[] { "GET /autocodes/"+autoCode.AutoCodeNum+"/Whole" },TakeRequests());
			}
		}

		[TestMethod]
		public void AutoCode_CodeInAnotherAutoCode_IsTheApisRefusal_NothingShownAsSaved() {
			B.AutoCode autoCode=new B.AutoCode { Description="Crown" };
			AutoCodeEdit autoCodeEdit=new AutoCodeEdit(autoCode,new List<B.AutoCodeItem> { MakeItem(0,2740) });
			Fake.NextRefusal=FakeSetupWholesApi.MakeProblem(409,"code_in_use","That procedure code is already in use in a different auto code.");
			Assert.IsFalse(SetupListsL.TrySave(autoCodeEdit.Save));
			CollectionAssert.AreEqual(new[] { "That procedure code is already in use in a different auto code." },_listShown);
			Assert.AreEqual(0,autoCode.AutoCodeNum);
			Assert.IsTrue(SetupListsL.TrySave(autoCodeEdit.Save),"A refusal did nothing, so the same save can be tried again.");
			Assert.AreEqual(1,Fake.CountWrites);
		}

		[TestMethod]
		public void AutoCode_AnswerLost_SavedAgain_IsOneAutoCode() {
			B.AutoCode autoCode=new B.AutoCode { Description="Crown" };
			AutoCodeEdit autoCodeEdit=new AutoCodeEdit(autoCode,new List<B.AutoCodeItem> { MakeItem(0,2740) });
			Fake.CountAnswersToLose=2;//The transport itself sends it a second time.
			Assert.ThrowsExactly<ApiUnavailableException>(() => autoCodeEdit.Save());
			autoCodeEdit.Save();
			Assert.AreEqual(1,Fake.CountWrites);
			Assert.AreEqual(1,_server.GetRequests().Select(x => x.GetHeader("Idempotency-Key")).Distinct().Count());
			//An existing one: the same save again is sent word for word, and the API answers as it did.
			AutoCodeEdit autoCodeEditOld=OpenAutoCode(out B.AutoCode autoCodeOld);
			int countWrites=Fake.CountWrites;
			autoCodeOld.IsHidden=true;
			Fake.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => autoCodeEditOld.Save());
			autoCodeEditOld.Save();
			Assert.AreEqual(countWrites+1,Fake.CountWrites);
			Assert.IsTrue((bool)Fake.Get("autocodes",autoCodeOld.AutoCodeNum)!["IsHidden"]!);
		}

		[TestMethod]
		public void AutoCode_Delete_InUse_NamesTheButtons() {
			ProcButtons.FillCacheFromTable(B.Crud.ProcButtonCrud.ListToTable(new List<B.ProcButton>(),"ProcButton"));
			ProcButtonItems.FillCacheFromTable(B.Crud.ProcButtonItemCrud.ListToTable(new List<ProcButtonItem>(),"ProcButtonItem"));
			OpenAutoCode(out B.AutoCode autoCode);
			JsonObject jsonObjectProblem=FakeSetupWholesApi.MakeProblem(409,"in_use","In use.");
			jsonObjectProblem["count"]=2;
			jsonObjectProblem["references"]=new JsonArray(new JsonObject { ["kind"]="ProcButton",["num"]=8,["text"]="record 8",["name"]="Crown" },
				new JsonObject { ["kind"]="ProcButton",["num"]=9,["text"]="record 9",["name"]="Bridge" });
			Fake.NextRefusal=jsonObjectProblem;
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => AutoCodes.Delete(autoCode));
			Assert.AreEqual("Not allowed to delete autocode because it is in use.  Procedure buttons using this autocode include Crown; Bridge",ex.Message);
			AutoCodes.Delete(autoCode);
			Assert.IsNull(Fake.Get("autocodes",autoCode.AutoCodeNum));
		}

		[TestMethod]
		public void AutoCode_Checks_AreThoseOfItsWindow() {
			Assert.AreEqual("",AutoCodeEdit.GetProblem(new List<B.AutoCodeItem> { MakeItem(1,1) }),"No conditions: one code.");
			Assert.AreEqual("All AutoCode items must have the same number of conditions.",
				AutoCodeEdit.GetProblem(new List<B.AutoCodeItem> { MakeItem(1,1,AutoCondition.Maxillary),MakeItem(2,2) }));
			Assert.AreEqual("Cannot have two AutoCode Items with duplicate conditions.",
				AutoCodeEdit.GetProblem(new List<B.AutoCodeItem> { MakeItem(1,1,AutoCondition.Maxillary),MakeItem(2,2,AutoCondition.Maxillary) }));
			Assert.AreEqual("Cannot have both Posterior and Premolar/Molar categories.",
				AutoCodeEdit.GetProblem(new List<B.AutoCodeItem> { MakeItem(1,1,AutoCondition.Posterior),MakeItem(2,2,AutoCondition.Molar) }));
			Assert.AreEqual("Anterior condition is present without any corresponding posterior or premolar/molar condition.",
				AutoCodeEdit.GetProblem(new List<B.AutoCodeItem> { MakeItem(1,1,AutoCondition.Anterior),MakeItem(2,2,AutoCondition.First) }));
			Assert.AreEqual("When using 1 condition(s), you must use conditions from 1 logical categories. You are using conditions from 2 logical categories.",
				AutoCodeEdit.GetProblem(new List<B.AutoCodeItem> { MakeItem(1,1,AutoCondition.Maxillary),MakeItem(2,2,AutoCondition.First) }));
			Assert.AreEqual("For the condition categories you are using, you should have 3 entries in your list. You have 2.",
				AutoCodeEdit.GetProblem(new List<B.AutoCodeItem> { MakeItem(1,1,AutoCondition.Anterior),MakeItem(2,2,AutoCondition.Molar) }));
			//Front and back teeth, one to five surfaces: ten.
			AutoCondition[] arraySurfaces=new[] { AutoCondition.One_Surf,AutoCondition.Two_Surf,AutoCondition.Three_Surf,AutoCondition.Four_Surf,AutoCondition.Five_Surf };
			List<B.AutoCodeItem> listItems=arraySurfaces.SelectMany(x => new[] { MakeItem(1,1,AutoCondition.Anterior,x),MakeItem(1,1,AutoCondition.Posterior,x) }).ToList();
			Assert.AreEqual("",AutoCodeEdit.GetProblem(listItems));
			//Anterior, premolar and molar with primary or permanent: five, as there is no primary premolar.
			Assert.AreEqual("",AutoCodeEdit.GetProblem(new List<B.AutoCodeItem> { MakeItem(1,1,AutoCondition.Anterior,AutoCondition.Primary),
				MakeItem(1,1,AutoCondition.Anterior,AutoCondition.Permanent),MakeItem(1,1,AutoCondition.Premolar,AutoCondition.Permanent),
				MakeItem(1,1,AutoCondition.Molar,AutoCondition.Primary),MakeItem(1,1,AutoCondition.Molar,AutoCondition.Permanent) }));
		}

		[TestMethod]
		public void DefaultLists_AreTheApis_ByTheCountrysCodes() {
			CultureInfo cultureInfo=CultureInfo.CurrentCulture;
			try {
				CultureInfo.CurrentCulture=new CultureInfo("en-US");
				AutoCodes.SetToDefault();
				Assert.AreEqual("{\"CodeSystem\":\"CDT\"}",GetBodySent().ToJsonString());
				CultureInfo.CurrentCulture=new CultureInfo("fr-CA");
				ProcButtons.SetToDefault();
				ProcButtonQuicks.SetToDefault();
				Assert.AreEqual("{\"CodeSystem\":\"CDA\"}",GetBodySent().ToJsonString());
			}
			finally {
				CultureInfo.CurrentCulture=cultureInfo;
			}
			CollectionAssert.AreEqual(new[] { "POST /autocodes/Reset","POST /procbuttons/Reset" },TakeRequests(),"The quick buttons are reset with the buttons.");
		}
		#endregion Auto codes

		#region Procedure buttons
		[TestMethod]
		public void ProcButton_NewThenMovedToAnotherCategory_WithItsVisits() {
			ProcButtons.FillCacheFromTable(B.Crud.ProcButtonCrud.ListToTable(new List<B.ProcButton> { new B.ProcButton { ProcButtonNum=1,Category=5,ItemOrder=7 },
				new B.ProcButton { ProcButtonNum=2,Category=6,ItemOrder=4 },new B.ProcButton { ProcButtonNum=3,Category=6 } },"ProcButton"));
			B.ProcButton procButton=new B.ProcButton { Category=5,Description="Crown",ButtonImage="" };
			List<ProcButtonCodeVisit> listCodeVisits=new List<ProcButtonCodeVisit> { new ProcButtonCodeVisit { CodeNum=2740,Visit=1 },new ProcButtonCodeVisit { CodeNum=4119 } };
			List<ProcButtonCodeVisit> listReversed=listCodeVisits.AsEnumerable().Reverse().ToList();
			new ProcButtonEdit(procButton,new ProcButtonCodeVisit[0],new long[0]).Save(listCodeVisits,new List<long> { 91,90 });
			JsonObject jsonObject=GetBodySent();
			Assert.AreEqual("[{\"CodeNum\":2740,\"Visit\":1},{\"CodeNum\":4119,\"Visit\":null}]",jsonObject["Codes"]!.ToJsonString());
			Assert.AreEqual("[91,90]",jsonObject["AutoCodeNums"]!.ToJsonString());
			Assert.AreEqual(8,(int)jsonObject["ItemOrder"]!,"After every other button, whatever holes a deleted one left (bug 29).");
			CollectionAssert.AreEqual(new[] { "POST /procbuttons/Save" },TakeRequests());
			Assert.IsTrue(procButton.ProcButtonNum>0);
			//Its codes in another order are a change; its place is not sent while its category stays.
			ProcButtonEdit procButtonEdit=new ProcButtonEdit(procButton,listCodeVisits,new long[] { 91,90 });
			procButtonEdit.Save(listCodeVisits,new List<long> { 91,90 });
			Assert.AreEqual(0,TakeRequests().Count);
			procButtonEdit.Save(listReversed,new List<long> { 91,90 });
			Assert.IsFalse(GetBodySent().ContainsKey("ItemOrder"));
			Assert.AreEqual("4119;2740",Texts(Fake.Get("procbuttons",procButton.ProcButtonNum)!["Codes"],"CodeNum"));
			procButtonEdit=new ProcButtonEdit(procButton,listReversed,new long[] { 91,90 });
			procButton.Category=6;
			procButtonEdit.Save(listReversed,new List<long> { 91,90 });
			Assert.AreEqual(5,(int)GetBodySent()["ItemOrder"]!,"Last in its new category, whatever holes it has.");
			TakeRequests();
			//The Chart and Edit Procedure Button ask for the codes with their visits.
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.SetupLists;
			try {
				Assert.AreEqual("4119 0, 2740 1",string.Join(", ",ProcButtonItemVisits.GetCodeVisitsForButton(procButton.ProcButtonNum).Select(x => x.CodeNum+" "+x.Visit)));
				CollectionAssert.AreEqual(new[] { "GET /procbuttons/"+procButton.ProcButtonNum+"/Whole" },TakeRequests());
				Assert.AreEqual(0,ProcButtonItemVisits.GetCodeVisitsForButton(987654).Count);
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			TakeRequests();
			ProcButtons.Delete(procButton);
			CollectionAssert.AreEqual(new[] { "GET /procbuttons/"+procButton.ProcButtonNum+"/Whole","DELETE /procbuttons/"+procButton.ProcButtonNum },TakeRequests());
		}
		#endregion Procedure buttons

		#region Prescription templates
		[TestMethod]
		public void RxDef_ItsAlertsInOneRequest_AndTheMergeOfAny() {
			B.RxDef rxDef=new B.RxDef { Drug="Amoxicillin 500 mg",Sig="1 tab",RxCui=308191,IsControlled=true };
			RxDefEdit rxDefEdit=new RxDefEdit(rxDef,new List<B.RxAlert>());
			rxDefEdit.InsertAlert(new B.RxAlert { AllergyDefNum=4 });
			rxDefEdit.InsertAlert(new B.RxAlert { DiseaseDefNum=5 });
			B.RxAlert rxAlert=rxDefEdit.GetAlerts()[1];
			rxAlert.NotificationMsg="Ask first.";
			rxDefEdit.UpdateAlert(rxAlert);
			rxDefEdit.DeleteAlert(rxDefEdit.GetAlerts()[0]);
			rxDefEdit.Save();
			JsonObject jsonObject=GetBodySent();
			Assert.AreEqual("[{\"RxAlertNum\":null,\"DiseaseDefNum\":5,\"AllergyDefNum\":null,\"MedicationNum\":null,\"NotificationMsg\":\"Ask first.\","
				+"\"IsHighSignificance\":false}]",jsonObject["Alerts"]!.ToJsonString());
			Assert.AreEqual(308191,(long)jsonObject["RxCui"]!);
			Assert.AreEqual("",(string)jsonObject["Notes"]!,"Null text is empty text.");
			CollectionAssert.AreEqual(new[] { "POST /rxdefs/Save" },TakeRequests());
			//The next time it is opened, its alerts come with it.
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.SetupLists;
			try {
				B.RxAlert rxAlertRead=new RxDefEdit(rxDef).GetAlerts().Single();
				Assert.AreEqual(rxDef.RxDefNum+" 5 0 0 Ask first. False",rxAlertRead.RxDefNum+" "+rxAlertRead.DiseaseDefNum+" "+rxAlertRead.AllergyDefNum+" "+rxAlertRead.MedicationNum+" "+rxAlertRead.NotificationMsg+" "
					+rxAlertRead.IsHighSignificance);
				CollectionAssert.AreEqual(new[] { "GET /rxdefs/"+rxDef.RxDefNum+"/Whole" },TakeRequests());
				Assert.AreEqual(0,RxAlerts.Refresh(987654).Count);
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
			TakeRequests();
			RxDefs.Combine(new List<long> { 7,rxDef.RxDefNum,8 },7);
			jsonObject=GetBodySent();
			Assert.AreEqual(7,(long)jsonObject["RxDefNumInto"]!);
			Assert.AreEqual("["+rxDef.RxDefNum+",8]",jsonObject["RxDefNumsFrom"]!.ToJsonString());
			CollectionAssert.AreEqual(new[] { "POST /rxdefs/Merge" },TakeRequests());
		}
		#endregion Prescription templates

		#region Mount layouts
		private static B.MountDef MakeMountDef() {
			return new B.MountDef { Description="Photos",Width=600,Height=400,ColorBack=Color.White,ColorFore=Color.Black,ColorTextBack=Color.White,ScaleValue="0 0" };
		}

		[TestMethod]
		public void MountDef_NewPhotoMount_SlotsInTheirOrder_EveryPictureSlotAPhoto() {
			B.MountDef mountDef=MakeMountDef();
			MountDefEdit mountDefEdit=new MountDefEdit(mountDef,new List<B.MountItemDef>(),new List<B.MountItemDefGuide>());
			B.MountItemDef mountItemDefA=new B.MountItemDef { IsNew=true,ItemOrder=2,Xpos=10,ToothNumbers="8,9" };
			mountDefEdit.InsertItem(mountItemDefA);
			Assert.IsFalse(mountItemDefA.IsNew,"Its window changes it from now on, and does not add it again.");
			Assert.AreEqual("",mountItemDefA.TextShowing,"The window takes what is not empty for a text item, and gives it no number.");
			mountDefEdit.InsertItem(new B.MountItemDef { ItemOrder=1,Xpos=20 });
			mountDefEdit.InsertItem(new B.MountItemDef { ItemOrder=0,TextShowing="[NameLF]",FontSize=12.5f });
			mountDefEdit.UpsertGuide(new B.MountItemDefGuide { MountItemDefNum=mountItemDefA.MountItemDefNum,GuideLabel="Face",SlotKind=MountSlotKind.Extraoral });
			Assert.IsTrue(mountDefEdit.IsMixedMount());
			CollectionAssert.AreEqual(new[] { 0,1,2 },mountDefEdit.GetItems().Select(x => x.ItemOrder).ToArray());
			mountDefEdit.Save(isPhotoMount:true);
			JsonObject jsonObject=GetBodySent();
			Assert.IsTrue((bool)jsonObject["IsPhotoMount"]!);
			Assert.AreEqual("0;20;10",Texts(jsonObject["Items"],"Xpos"),"The place of a slot is its place in Items.");
			Assert.IsFalse(jsonObject["Items"]![0]!.AsObject().ContainsKey("ItemOrder"));
			Assert.IsTrue(jsonObject["Items"]![0]!.AsObject().ContainsKey("Guide") && jsonObject["Items"]![0]!["Guide"]==null,"Text has no guide.");
			Assert.AreEqual("12.5",jsonObject["Items"]![0]!["FontSize"]!.ToJsonString());
			Assert.AreEqual("Intraoral",(string)jsonObject["Items"]![1]!["Guide"]!["SlotKind"]!);
			Assert.AreEqual("{\"GuideLabel\":\"Face\",\"IsMirror\":false,\"SlotKind\":\"Extraoral\"}",jsonObject["Items"]![2]!["Guide"]!.ToJsonString());
			Assert.AreEqual(Color.White.ToArgb(),(int)jsonObject["ColorBack"]!);
			CollectionAssert.AreEqual(new[] { "POST /mountdefs/Save" },TakeRequests());
			Assert.IsTrue(mountDef.MountDefNum>0);
		}

		///<summary>As ASlotAboveTheMount_IsNamed_AndTheLayoutIsNotSent (MountsRouteTests), for a layout of Setup.</summary>
		[TestMethod]
		public void MountDef_ASlotAboveTheLayout_IsNamed_AndNothingIsSent() {
			B.MountDef mountDef=MakeMountDef();
			MountDefEdit mountDefEdit=new MountDefEdit(mountDef,new List<B.MountItemDef>(),new List<B.MountItemDefGuide>());
			mountDefEdit.InsertItem(new B.MountItemDef { ItemOrder=1,Width=100,Height=100 });
			B.MountItemDef mountItemDef=new B.MountItemDef { ItemOrder=2,Xpos=24,Ypos=-16,Width=100,Height=100 };
			mountDefEdit.InsertItem(mountItemDef);
			ApiException ex=Assert.Throws<ApiException>(() => mountDefEdit.Save(isPhotoMount:false));
			Assert.AreEqual("Slot #2 is above or left of the mount. Please drag it into the mount, then save again.",ex.Message);
			Assert.AreEqual(0,TakeRequests().Count);
			mountItemDef.Ypos=16;
			mountDefEdit.Save(isPhotoMount:false);
			CollectionAssert.AreEqual(new[] { "POST /mountdefs/Save" },TakeRequests());
			//One that is stored there since an earlier version stops nothing, unless it is moved further out.
			JsonArray jsonArrayItems=Fake.Get("mountdefs",mountDef.MountDefNum)!["Items"]!.DeepClone().AsArray();
			jsonArrayItems[0]!["Ypos"]=-16;
			Fake.ChangeElsewhere("mountdefs",mountDef.MountDefNum,"Items",jsonArrayItems);
			List<B.MountItemDef> listItems=new List<B.MountItemDef> {
				new B.MountItemDef { MountItemDefNum=(long)jsonArrayItems[0]!["MountItemDefNum"]!,ItemOrder=1,Ypos=-16,Width=100,Height=100 },
				new B.MountItemDef { MountItemDefNum=(long)jsonArrayItems[1]!["MountItemDefNum"]!,ItemOrder=2,Xpos=24,Ypos=16,Width=100,Height=100 } };
			mountDefEdit=new MountDefEdit(mountDef,listItems,new List<B.MountItemDefGuide>());
			listItems[0].Ypos=-17;
			Assert.AreEqual(B.MountSlotPlaces.CodeOutside,Assert.Throws<ApiException>(() => mountDefEdit.Save(isPhotoMount:false)).Code);
			listItems[0].Ypos=-16;
			mountDef.Description="Bitewings";
			mountDefEdit.Save(isPhotoMount:false);
			Assert.AreEqual("-16;16",Texts(GetBodySent()["Items"],"Ypos"));
		}

		[TestMethod]
		public void MountDef_BecomesAnXrayMount_SlotsTradePlaces_AndOneSlotIsRotatedOutsideItsWindow() {
			B.MountDef mountDef=MakeMountDef();
			MountDefEdit.SaveNew(mountDef,new List<B.MountItemDef> { new B.MountItemDef { MountItemDefNum=-1,ItemOrder=1 },new B.MountItemDef { MountItemDefNum=-2,ItemOrder=2 } },
				new List<B.MountItemDefGuide> { new B.MountItemDefGuide { MountItemDefNum=-2,GuideLabel="Upper",IsMirror=true,SlotKind=MountSlotKind.Intraoral } },true);
			JsonArray jsonArray=Fake.Get("mountdefs",mountDef.MountDefNum)!["Items"]!.AsArray();
			long keyA=(long)jsonArray[0]!["MountItemDefNum"]!;
			long keyB=(long)jsonArray[1]!["MountItemDefNum"]!;
			List<B.MountItemDef> listItems=new List<B.MountItemDef> { new B.MountItemDef { MountItemDefNum=keyA,ItemOrder=1 },new B.MountItemDef { MountItemDefNum=keyB,ItemOrder=2 } };
			MountDefEdit mountDefEdit=new MountDefEdit(mountDef,listItems,new List<B.MountItemDefGuide> {
				new B.MountItemDefGuide { MountItemDefNum=keyA,GuideLabel="",SlotKind=MountSlotKind.Intraoral },
				new B.MountItemDefGuide { MountItemDefNum=keyB,GuideLabel="Upper",IsMirror=true,SlotKind=MountSlotKind.Intraoral } });
			mountDefEdit.Save(true);
			Assert.AreEqual(1,Fake.CountWrites,"As it is stored: not written again.");
			(listItems[0].ItemOrder,listItems[1].ItemOrder)=(2,1);
			mountDefEdit.Save(false);
			JsonObject jsonObject=GetBodySent();
			Assert.AreEqual(keyB+";"+keyA,Texts(jsonObject["Items"],"MountItemDefNum"));
			Assert.AreEqual("{\"GuideLabel\":\"Upper\",\"IsMirror\":false,\"SlotKind\":\"Radiograph\"}",jsonObject["Items"]![0]!["Guide"]!.ToJsonString());
			Assert.IsNull(jsonObject["Items"]![1]!["Guide"],"An X-ray slot with no label keeps no guide.");
			//Always rotate this slot: the one slot, with everything else left as it is.
			MountItemDefs.Update(new B.MountItemDef { MountDefNum=mountDef.MountDefNum,MountItemDefNum=keyA,ItemOrder=2,RotateOnAcquire=90 });
			jsonObject=GetBodySent();
			Assert.AreEqual("null;90",Texts(jsonObject["Items"],"RotateOnAcquire"));
			Assert.IsFalse(jsonObject.ContainsKey("Description"));
			Assert.AreEqual("Upper",(string)Fake.Get("mountdefs",mountDef.MountDefNum)!["Items"]![0]!["Guide"]!["GuideLabel"]!);
			Assert.ThrowsExactly<ApiPreconditionFailedException>(() => MountItemDefs.Update(new B.MountItemDef { MountDefNum=mountDef.MountDefNum,MountItemDefNum=9 }));
			MountDefs.Delete(mountDef.MountDefNum);
			Assert.IsNull(Fake.Get("mountdefs",mountDef.MountDefNum));
		}

		///<summary>READS-IMAGES: opened, slots and guides are one question, and OK with nothing changed saves nothing. No database is there.</summary>
		[TestMethod]
		public void MountDef_ReadThroughTheApi_IsOneQuestion_AndUnchangedItIsNotSaved() {
			B.MountDef mountDef=MakeMountDef();
			MountDefEdit.SaveNew(mountDef,new List<B.MountItemDef> {
				new B.MountItemDef { MountItemDefNum=-1,ItemOrder=1,Xpos=10,Ypos=20,Width=160,Height=120,RotateOnAcquire=90,ToothNumbers="3",TextShowing="" },
				new B.MountItemDef { MountItemDefNum=-2,ItemOrder=2,Xpos=200,Ypos=20,Width=160,Height=120,ToothNumbers="",TextShowing="" } },
				new List<B.MountItemDefGuide> { new B.MountItemDefGuide { MountItemDefNum=-1,GuideLabel="",SlotKind=MountSlotKind.Intraoral },
					new B.MountItemDefGuide { MountItemDefNum=-2,GuideLabel="Upper",IsMirror=true,SlotKind=MountSlotKind.Extraoral } },true);
			TakeRequests();
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.SetupLists;
			try {
				MountDefEdit mountDefEdit=new MountDefEdit(mountDef);
				CollectionAssert.AreEqual(new[] { "GET /mountdefs/"+mountDef.MountDefNum+"/Whole" },TakeRequests());
				List<B.MountItemDef> listItems=mountDefEdit.GetItems();
				Assert.AreEqual("10,20,160,120,90,3;200,20,160,120,0,",string.Join(";",listItems.Select(x => x.Xpos+","+x.Ypos+","+x.Width+","+x.Height+","+x.RotateOnAcquire+","+x.ToothNumbers)));
				B.MountItemDefGuide mountItemDefGuide=mountDefEdit.GetGuide(listItems[1].MountItemDefNum)!;
				Assert.AreEqual("Upper,True,Extraoral",mountItemDefGuide.GuideLabel+","+mountItemDefGuide.IsMirror+","+mountItemDefGuide.SlotKind);
				Assert.IsTrue(mountDefEdit.IsPhotoMount());
				Assert.IsFalse(mountDefEdit.IsMixedMount());
				int countWrites=Fake.CountWrites;
				mountDefEdit.Save(true);
				Assert.AreEqual(countWrites,Fake.CountWrites,"As it is stored: not written again.");
				Assert.AreEqual(2,MountItemDefs.GetForMountDef(mountDef.MountDefNum).Count);
				Assert.AreEqual(0,MountItemDefs.GetForMountDef(mountDef.MountDefNum+1000).Count,"A layout that is gone has no slots.");
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}
		#endregion Mount layouts

		#region Patient fields
		private PatFieldDefEdit OpenPatField(PatFieldDef patFieldDef,params string[] arrayItems) {
			JsonObject jsonObject=new JsonObject { ["FieldName"]=patFieldDef.FieldName,["FieldType"]=patFieldDef.FieldType.ToString(),["IsHidden"]=patFieldDef.IsHidden,
				["PickItems"]=new JsonArray(arrayItems.Select((x,i) => (JsonNode?)new JsonObject { ["PatFieldPickItemNum"]=(long)(i+1),["Name"]=x,["Abbreviation"]="",
					["IsHidden"]=false,["ItemOrder"]=i }).ToArray()) };
			patFieldDef.PatFieldDefNum=Fake.Add("patfielddefs",jsonObject);
			PatFieldDefs.FillCacheFromTable(B.Crud.PatFieldDefCrud.ListToTable(new List<PatFieldDef> { patFieldDef },"PatFieldDef"));
			PatFieldPickItems.FillCacheFromTable(B.Crud.PatFieldPickItemCrud.ListToTable(arrayItems.Select((x,i) => new B.PatFieldPickItem { PatFieldPickItemNum=i+1,
				PatFieldDefNum=patFieldDef.PatFieldDefNum,Name=x,Abbreviation="",ItemOrder=i }).ToList(),"PatFieldPickItem"));
			return new PatFieldDefEdit(patFieldDef);
		}

		[TestMethod]
		public void PatField_ItemsRenamedAddedDeletedAndMoved_InOneRequest() {
			PatFieldDef patFieldDef=new PatFieldDef { FieldName="Referred by",FieldType=PatFieldType.PickList };
			PatFieldDefEdit patFieldDefEdit=OpenPatField(patFieldDef,"Friend","Radio","Web");
			List<B.PatFieldPickItem> listItems=patFieldDefEdit.GetItems();
			patFieldDefEdit.SaveItem(listItems[0],"A friend","Fr",false);
			patFieldDefEdit.DeleteItem(listItems[1]);
			patFieldDefEdit.SaveItem(new B.PatFieldPickItem(),"Sign","",false);
			listItems=patFieldDefEdit.GetItems();
			listItems.Reverse();
			patFieldDefEdit.SetOrder(listItems);
			Assert.AreEqual(0,TakeRequests().Count);
			patFieldDefEdit.Save("Referred by");
			JsonObject jsonObject=GetBodySent();
			Assert.AreEqual("null;3;1",Texts(jsonObject["PickItems"],"PatFieldPickItemNum"),"The place in the list is the order.");
			Assert.AreEqual("Sign;Web;A friend",Texts(jsonObject["PickItems"],"Name"));
			Assert.IsFalse(jsonObject.ContainsKey("ItemOrder"),"The field's own place is the list's.");
			CollectionAssert.AreEqual(new[] { "GET /patfielddefs/"+patFieldDef.PatFieldDefNum+"/Whole","POST /patfielddefs/Save" },TakeRequests());
			PatFieldDefs.Delete(patFieldDef);
			Assert.IsNull(Fake.Get("patfielddefs",patFieldDef.PatFieldDefNum));
		}

		///<summary>Parity: the API renames the super family grid's columns with the field; the program writes none of them (no database is here), and reads them again.
		///</summary>
		[TestMethod]
		public void PatField_Renamed_TheGridsColumnsFollowWithIt_AndAreReadAgain() {
			PatFieldDef patFieldDef=new PatFieldDef { FieldName="Referred by",FieldType=PatFieldType.PickList };
			PatFieldDefEdit patFieldDefEdit=OpenPatField(patFieldDef,"Friend");
			patFieldDefEdit.Save("Referred by");
			Assert.IsFalse(patFieldDefEdit.IsDisplayFieldRenamed);
			patFieldDef.FieldName="Sent by";
			TakeRequests();
			patFieldDefEdit.Save("Referred by");
			Assert.IsTrue(patFieldDefEdit.IsDisplayFieldRenamed);
			Assert.AreEqual("Sent by",(string)GetBodySent()["FieldName"]!);
			CollectionAssert.AreEqual(new[] { "GET /patfielddefs/"+patFieldDef.PatFieldDefNum+"/Whole","POST /patfielddefs/Save" },TakeRequests());
		}

		[TestMethod]
		public void PatField_Merge_IsSavedAtOnce_AndTheRestCanStillBeSaved() {
			PatFieldDef patFieldDef=new PatFieldDef { FieldName="Referred by",FieldType=PatFieldType.PickList };
			PatFieldDefEdit patFieldDefEdit=OpenPatField(patFieldDef,"Friend","Family","Web");
			List<B.PatFieldPickItem> listItems=patFieldDefEdit.GetItems();
			Assert.AreEqual("",patFieldDefEdit.GetMergeProblem(listItems[0],listItems[1]));
			patFieldDefEdit.Merge(listItems[0],listItems[1]);
			JsonObject jsonObject=GetBodySent();
			Assert.AreEqual("1 2",jsonObject["PatFieldPickItemNumInto"]+" "+jsonObject["PatFieldPickItemNumFrom"]);
			CollectionAssert.AreEqual(new[] { "Friend/Family","Web" },patFieldDefEdit.GetItems().Select(x => x.Name).ToArray());
			patFieldDefEdit.SaveItem(patFieldDefEdit.GetItems()[1],"Site","",false);
			Assert.AreNotEqual("",patFieldDefEdit.GetMergeProblem(patFieldDefEdit.GetItems()[0],patFieldDefEdit.GetItems()[1]),"A new name is not stored yet.");
			patFieldDefEdit.Save("Referred by");
			Assert.AreEqual("Friend/Family;Site",Texts(Fake.Get("patfielddefs",patFieldDef.PatFieldDefNum)!["PickItems"],"Name"));
		}

		[TestMethod]
		public void PatField_InUse_NamesThePatientsOnTheScreen_NeverInTheLog() {
			PatFieldDef patFieldDef=new PatFieldDef { FieldName="Hobby" };
			OpenPatField(patFieldDef);
			JsonObject jsonObjectProblem=FakeSetupWholesApi.MakeProblem(409,"in_use","In use by patients.");
			jsonObjectProblem["count"]=9;
			jsonObjectProblem["references"]=new JsonArray(new JsonObject { ["kind"]="Patient",["num"]=12,["text"]="record 12",["name"]="Example, Ann" },new JsonObject { ["kind"]="Patient",["num"]=13,["text"]="record 13" });
			Fake.NextRefusal=jsonObjectProblem;
			ApplicationException ex=Assert.ThrowsExactly<ApplicationException>(() => PatFieldDefs.Delete(patFieldDef));
			Assert.AreEqual("Not allowed to delete. Already in use by 9 patients, including \r\nExample, Ann\r\nPatient 13\r\n",ex.Message);
			Assert.IsFalse(_listLog.Any(x => x.Contains("Ann")));
		}

		///<summary>The API names the items that patients have, and no patients. The message said "in use by 1 patients, including", and then nothing.</summary>
		[TestMethod]
		public void PatField_WhosePickListIsInUse_NamesTheItems() {
			PatFieldDef patFieldDef=new PatFieldDef { FieldName="Shirt",FieldType=PatFieldType.PickList };
			OpenPatField(patFieldDef,"Red","Blue");
			JsonObject jsonObjectProblem=FakeSetupWholesApi.MakeProblem(409,"in_use","Not allowed to delete. These pick list items are still in use:");
			jsonObjectProblem["count"]=1;
			jsonObjectProblem["detail"]="Red";
			Fake.NextRefusal=jsonObjectProblem;
			Assert.AreEqual("Not allowed to delete. These pick list items are still in use:\r\nRed",Assert.ThrowsExactly<ApplicationException>(() => PatFieldDefs.Delete(patFieldDef)).Message);
		}
		#endregion Patient fields

		#region HL7 definitions
		private static B.HL7Def MakeHL7Def(bool isInternal) {
			return new B.HL7Def { Description="Synthetic",IsInternal=isInternal,InternalType=HL7InternalType.HL7v2_6,FieldSeparator="|",EscapeCharacter="\\",HL7Server="SERVER1",
				hl7DefMessages=new List<B.HL7DefMessage> { new B.HL7DefMessage { MessageType=MessageTypeHL7.ADT,EventType=EventTypeHL7.A04,InOrOut=InOutHL7.Outgoing,
					MessageStructure=MessageStructureHL7.ADT_A01,ListHL7DefSegments=new List<B.HL7DefSegment> { new B.HL7DefSegment { SegmentName=SegmentNameHL7.MSH,
						hl7DefFields=new List<B.HL7DefField> { new B.HL7DefField { OrdinalPos=1,FieldName="separators^~\\&",DataType=DataTypeHL7.ST,FixedText="",TableId="" } } } } } } };
		}

		[TestMethod]
		public void HL7Def_CopyWithItsTree_ThenOneFieldAdded() {
			B.HL7Def hL7Def=MakeHL7Def(false);
			hL7Def.hl7DefMessages[0].HL7DefMessageNum=77;//of the definition it is a copy of
			Assert.AreEqual(HL7Defs.InsertDeep(hL7Def),hL7Def.HL7DefNum);
			JsonObject jsonObject=GetBodySent();
			Assert.IsNull(jsonObject["Messages"]![0]!["HL7DefMessageNum"],"A copy's rows are new.");
			Assert.AreEqual("separators^~\\&",(string)jsonObject["Messages"]![0]!["Segments"]![0]!["Fields"]![0]!["FieldName"]!);
			Assert.IsFalse(jsonObject.ContainsKey("SftpPassword"));
			CollectionAssert.AreEqual(new[] { "POST /hl7defs/Save" },TakeRequests());
			//As the window loads it.
			JsonNode jsonNodeMessage=Fake.Get("hl7defs",hL7Def.HL7DefNum)!["Messages"]![0]!;
			hL7Def.hl7DefMessages[0].HL7DefMessageNum=(long)jsonNodeMessage["HL7DefMessageNum"]!;
			hL7Def.hl7DefMessages[0].ListHL7DefSegments[0].HL7DefSegmentNum=(long)jsonNodeMessage["Segments"]![0]!["HL7DefSegmentNum"]!;
			hL7Def.hl7DefMessages[0].ListHL7DefSegments[0].hl7DefFields[0].HL7DefFieldNum=(long)jsonNodeMessage["Segments"]![0]!["Fields"]![0]!["HL7DefFieldNum"]!;
			HL7DefEdit hL7DefEdit=new HL7DefEdit(hL7Def);
			hL7DefEdit.Save(null);
			Assert.AreEqual(0,TakeRequests().Count);
			HL7DefEdit.PutInOrder(hL7Def.hl7DefMessages[0].ListHL7DefSegments[0].hl7DefFields,new B.HL7DefField { OrdinalPos=0,FixedText="x" },x => x.OrdinalPos);
			hL7DefEdit.Save("typed-once");
			jsonObject=GetBodySent();
			Assert.AreEqual("typed-once",(string)jsonObject["SftpPassword"]!);
			Assert.AreEqual("0;1",Texts(jsonObject["Messages"]![0]!["Segments"]![0]!["Fields"],"OrdinalPos"));
			Assert.IsFalse(_listLog.Any(x => x.Contains("typed-once")));
			//The password that is stored is typed again, and goes with the same save.
			_server.ClearRequests();
			JsonArray jsonArrayFields=Fake.Get("hl7defs",hL7Def.HL7DefNum)!["Messages"]![0]!["Segments"]![0]!["Fields"]!.AsArray();
			for(int i=0;i<jsonArrayFields.Count;i++) {//as the window loads it
				hL7Def.hl7DefMessages[0].ListHL7DefSegments[0].hl7DefFields[i].HL7DefFieldNum=(long)jsonArrayFields[i]!["HL7DefFieldNum"]!;
			}
			hL7DefEdit=new HL7DefEdit(hL7Def);
			hL7Def.HL7Server="SERVER2";
			Fake.NextRefusal=FakeSetupWholesApi.MakeSecretNeeded("SftpPassword");
			hL7DefEdit.Save(null,x => {
				Assert.AreEqual("SftpPassword 0",x.Single().Name+" "+x.Single().ClinicNum);
				return new[] { "typed-twice" };
			});
			Assert.AreEqual(("SERVER2","typed-twice"),((string)GetBodySent()["HL7Server"]!,(string)GetBodySent()["SftpPassword"]!));
			Assert.IsFalse(_listLog.Any(x => x.Contains("typed-twice")));
			HL7Defs.Delete(hL7Def.HL7DefNum);
			Assert.IsNull(Fake.Get("hl7defs",hL7Def.HL7DefNum));
		}

		[TestMethod]
		public void HL7Def_BuiltIn_EnabledIsAdded_DisabledLosesItsRow() {
			B.HL7Def hL7Def=MakeHL7Def(true);
			hL7Def.IsEnabled=true;
			new HL7DefEdit(hL7Def).Save(null);
			long key=hL7Def.HL7DefNum;
			Assert.IsNotNull(Fake.Get("hl7defs",key));
			Assert.AreEqual(1,GetBodySent()["Messages"]!.AsArray().Count,"The API checks them; it stores none.");
			HL7DefEdit hL7DefEdit=new HL7DefEdit(hL7Def);
			hL7Def.IsEnabled=false;
			hL7DefEdit.Save(null);
			Assert.AreEqual(0,hL7Def.HL7DefNum);
			Assert.IsNull(Fake.Get("hl7defs",key));
		}

		[TestMethod]
		public void HL7Def_AnotherOneEnabled_IsRefused_NotSwitchedOff() {
			B.HL7Def hL7Def=MakeHL7Def(true);
			hL7Def.IsEnabled=true;
			Fake.NextRefusal=FakeSetupWholesApi.MakeProblem(409,"another_enabled","Only one HL7 process can be enabled.  Another HL7 definition is enabled.");
			Assert.IsFalse(SetupListsL.TrySave(() => new HL7DefEdit(hL7Def).Save(null)));
			Assert.AreEqual(1,_listShown.Count);
			Assert.AreEqual(0,hL7Def.HL7DefNum);
		}
		#endregion HL7 definitions
	}
}
