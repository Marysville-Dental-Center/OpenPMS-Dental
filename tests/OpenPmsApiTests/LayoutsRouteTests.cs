// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 4.6 and section 11): sheet layouts and eForm layouts through the OpenPMS API, each saved whole: what goes out for a new
// one, a copy and a change, what somebody else changed meanwhile, a lost answer, the eForm designer's draft with its translations, delete, import and the built-in forms.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class LayoutsRouteTests {
		private FormsKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new FormsKit();
			ServeSheetDefs();
			ServeEFormDefs();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region The API's side
		private void ServeSheetDefs() {
			_kit.Api.Serve(ApiOperations.SaveSheetDef,call => {
				long num=(long?)call.Body["SheetDefNum"]??_kit.Api.NextKey();
				string path="/sheetdefs/"+num+"/Whole";
				bool isNew=call.Body["SheetDefNum"]==null;
				JsonObject sheetDef=isNew ? FormsKit.ToJson(new B.SheetDef { SheetDefNum=num }) : _kit.Api.Documents[path]["SheetDef"]!.DeepClone().AsObject();
				FormsKit.Take(sheetDef,call.Body["SheetDef"]!.AsObject());
				sheetDef["RevID"]=isNew ? call.Body["RevID"]!.DeepClone() : (int)sheetDef["RevID"]!+1;
				List<JsonObject> listStored=isNew ? new List<JsonObject>() : _kit.Api.Documents[path]["Fields"]!.AsArray().Select(x => x!.DeepClone().AsObject()).ToList();
				List<JsonObject> listFields=call.Body["Fields"]!.AsArray().Select(x => {
					JsonObject field=x!["SheetFieldDefNum"]==null ? FormsKit.ToJson(new B.SheetFieldDef { SheetDefNum=num,SheetFieldDefNum=_kit.Api.NextKey() })
						: listStored.Single(y => (long)y["SheetFieldDefNum"]! ==(long)x["SheetFieldDefNum"]!);
					FormsKit.Take(field,x.AsObject());
					return field;
				}).ToList();
				JsonObject whole=new JsonObject { ["SheetDef"]=sheetDef,["Fields"]=ImagesCalls.ToArray(listFields) };
				_kit.Api.Documents[path]=whole;
				return whole.DeepClone();
			},call => call.Body["SheetDefNum"]==null ? "" : "/sheetdefs/"+call.Body["SheetDefNum"]+"/Whole");
			_kit.Api.Serve(ApiOperations.DeleteSheetDef,call => null,call => "/sheetdefs/"+call.Values[0]+"/Whole");
			_kit.Api.Serve(ApiOperations.ConvertUserDashboard,call => new JsonObject { ["SheetDefNum"]=88 });
		}

		private void ServeEFormDefs() {
			_kit.Api.Serve(ApiOperations.SaveEFormDef,call => {
				long num=(long?)call.Body["EFormDefNum"]??_kit.Api.NextKey();
				JsonObject eFormDef=FormsKit.ToJson(new B.EFormDef { EFormDefNum=num });
				FormsKit.Take(eFormDef,call.Body["EFormDef"]!.AsObject());
				List<JsonObject> listFields=call.Body["Fields"]!.AsArray().Select((x,i) => {
					JsonObject field=FormsKit.ToJson(new B.EFormFieldDef { EFormDefNum=num,EFormFieldDefNum=_kit.Api.NextKey(),ItemOrder=i });
					FormsKit.Take(field,x!.AsObject());
					field["Translations"]=x["Translations"]!.DeepClone();
					return field;
				}).ToList();
				JsonObject whole=new JsonObject { ["EFormDef"]=eFormDef,["Fields"]=ImagesCalls.ToArray(listFields) };
				_kit.Api.Documents["/eformdefs/"+num+"/Whole"]=whole;
				return whole.DeepClone();
			},call => call.Body["EFormDefNum"]==null ? "" : "/eformdefs/"+call.Body["EFormDefNum"]+"/Whole");
			_kit.Api.Serve(ApiOperations.DeleteEFormDef,call => null,call => "/eformdefs/"+call.Values[0]+"/Whole");
			_kit.Api.Serve(ApiOperations.CreateEFormDefs,call => new JsonObject { ["Items"]=new JsonArray(call.Body["EFormDefs"]!.AsArray()
				.Select(x => (JsonNode?)new JsonObject { ["EFormDefNum"]=_kit.Api.NextKey(),["Description"]=(string)x!["EFormDef"]!["Description"]!+" (2)" }).ToArray()) });
		}
		#endregion The API's side

		#region Sheet layouts
		private static B.SheetFieldDef FieldDef(string name,string value="",long num=0) {
			return new B.SheetFieldDef { SheetFieldDefNum=num,FieldType=B.SheetFieldType.StaticText,FieldName=name,FieldValue=value,FontName="Arial",FontSize=9,Width=100,Height=20,
				RadioButtonValue="",RadioButtonGroup="",ReportableName="",UiLabelMobile="",UiLabelMobileRadioButton="",Language="" };
		}

		private static B.SheetDef NewSheetDef() {
			return new B.SheetDef { Description="Consent",SheetType=B.SheetTypeEnum.Consent,FontName="Arial",FontSize=9,Width=850,Height=1100,PageCount=1,IsNew=true,RevID=3,
				SheetFieldDefs=new List<B.SheetFieldDef> { FieldDef("a","One",num:7),FieldDef("b","Two",num:8) } };
		}

		[TestMethod]
		public void ACopy_SendsNoNumbersOfTheOther_AndItsRevision_AndSaysWhenItHasNoDate() {
			B.SheetDef sheetDef=NewSheetDef();
			B.SheetDefs.InsertOrUpdate(sheetDef,isOldSheetDuplicate:true);
			JsonObject body=_kit.GetBody();
			_kit.AssertRequests("POST /sheetdefs/Save");
			Assert.IsTrue(body["Fields"]!.AsArray().All(x => !x!.AsObject().ContainsKey("SheetFieldDefNum")));
			Assert.AreEqual(3,(int)body["RevID"]!);
			Assert.IsTrue((bool)body["IsCopyWithoutDate"]!);
			Assert.IsFalse(sheetDef.IsNew);
			Assert.IsTrue(sheetDef.SheetDefNum>0 && sheetDef.SheetFieldDefs.All(x => x.SheetFieldDefNum>100));
		}

		private B.SheetDef StoredSheetDef() {
			B.SheetDef sheetDef=NewSheetDef();
			B.SheetDefs.InsertOrUpdate(sheetDef);
			_kit.TakeRequests();
			return sheetDef;
		}

		[TestMethod]
		public void AChange_IsTheWholeList_WithWhatDiffers_ALeftOutFieldIsDeleted() {
			B.SheetDef sheetDef=StoredSheetDef();
			SheetDefWindowSave sheetDefWindowSave=new SheetDefWindowSave(sheetDef);
			long numKept=sheetDef.SheetFieldDefs[1].SheetFieldDefNum;
			sheetDef.SheetFieldDefs.RemoveAt(0);
			sheetDef.SheetFieldDefs[0].FieldValue="Changed";
			sheetDef.SheetFieldDefs.Add(FieldDef("c","Three"));
			sheetDefWindowSave.Save(sheetDef);
			JsonArray jsonArrayFields=_kit.GetBody()["Fields"]!.AsArray();
			_kit.AssertRequests("GET /sheetdefs/"+sheetDef.SheetDefNum+"/Whole","POST /sheetdefs/Save");
			FormsKit.AssertJson("{'FieldValue':'Changed','SheetFieldDefNum':"+numKept+"}",jsonArrayFields[0]);
			Assert.AreEqual(2,jsonArrayFields.Count);
			Assert.AreEqual(4,sheetDef.RevID,"the API's");
		}

		[TestMethod]
		public void ALayoutDeletedElsewhere_IsSaidInTheProgramsWords_AndNothingIsSent() {
			B.SheetDef sheetDef=StoredSheetDef();
			SheetDefWindowSave sheetDefWindowSave=new SheetDefWindowSave(sheetDef);
			sheetDef.Description="Mine";
			_kit.Api.Documents.Remove("/sheetdefs/"+sheetDef.SheetDefNum+"/Whole");
			_kit.AssertSaysDeletedElsewhere("sheet layout",() => sheetDefWindowSave.Save(sheetDef));
			_kit.AssertRequests("GET /sheetdefs/"+sheetDef.SheetDefNum+"/Whole");
			long eFormDefNum=StoredEFormDef().EFormDef.EFormDefNum;
			_kit.Api.Documents.Remove("/eformdefs/"+eFormDefNum+"/Whole");
			_kit.AssertSaysDeletedElsewhere("eForm layout",() => LayoutSaves.ReadEFormDef(eFormDefNum));
		}

		[TestMethod]
		public void NothingChanged_NothingIsSent_AndWhatSomebodyElseChangedIsNotWrittenOver() {
			B.SheetDef sheetDef=StoredSheetDef();
			string path="/sheetdefs/"+sheetDef.SheetDefNum+"/Whole";
			new SheetDefWindowSave(sheetDef).Save(sheetDef);
			_kit.AssertRequests("GET "+path);
			SheetDefWindowSave sheetDefWindowSave=new SheetDefWindowSave(sheetDef);
			_kit.Api.Documents[path]["Fields"]![0]!["FieldValue"]="Theirs";
			sheetDef.Description="Mine";
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(() => sheetDefWindowSave.Save(sheetDef));
			StringAssert.Contains(ex.Message,SheetDefWindowSave.What);
			_kit.AssertRequests("GET "+path);
		}

		[TestMethod]
		public void ALostAnswer_OfANewLayout_MakesNoSecond_AndWhatWasChangedSinceIsSaved() {
			B.SheetDef sheetDef=NewSheetDef();
			SheetDefWindowSave sheetDefWindowSave=new SheetDefWindowSave(sheetDef);
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => sheetDefWindowSave.Save(sheetDef));
			sheetDef.SheetFieldDefs[1].FieldValue="Later";
			sheetDefWindowSave.Save(sheetDef);
			Assert.AreEqual(1,_kit.Api.Documents.Count);
			CollectionAssert.AreEquivalent(new[] { "One","Later" },_kit.Api.Documents.Values.Single()["Fields"]!.AsArray().Select(x => (string)x!["FieldValue"]!).ToArray());
		}

		[TestMethod]
		public void Delete_ReadsAndDeletes_AndARefusalNamesWhatUsesIt() {
			B.SheetDef sheetDef=StoredSheetDef();
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"in_use","The layout is in use.");
			ApiException ex=Assert.Throws<ApiException>(() => B.SheetDefs.DeleteObject(sheetDef.SheetDefNum));
			Assert.AreEqual("in_use",ex.Code);
			//Each kind of use in the program's own sentence, and one that this program does not know.
			_kit.Api.RefusalNext=new FakeSetupListsApi.Refusal(409,"in_use","The layout is in use.",x => x["UsedBy"]=new JsonArray(new JsonObject { ["Kind"]="Laboratory",["Count"]=2 },
				new JsonObject { ["Kind"]="ClinicDefault",["Count"]=1 },new JsonObject { ["Kind"]="SomethingNew",["Count"]=1 },new JsonObject { ["Kind"]="not a kind",["Count"]=1 }));
			ex=Assert.Throws<ApiException>(() => B.SheetDefs.DeleteObject(sheetDef.SheetDefNum));
			Assert.AreEqual("SheetDef is in use by laboratories. Not allowed to delete. (2)\r\nSheetDef is in use by clinics. Not allowed to delete.\r\n"
				+"SheetDef is in use elsewhere. Not allowed to delete.",OpenPmsDental.SetupListsL.GetText(ex));
			Assert.AreEqual("in_use",ex.Code);
			_kit.TakeRequests();
			B.SheetDefs.DeleteObject(sheetDef.SheetDefNum);
			_kit.AssertRequests("GET /sheetdefs/"+sheetDef.SheetDefNum+"/Whole","DELETE /sheetdefs/"+sheetDef.SheetDefNum);
			Assert.AreEqual(88,LayoutSaves.ConvertUserDashboard());
		}
		#endregion Sheet layouts

		#region eForm layouts
		private static B.EFormFieldDef EFieldDef(string label,long num=0) {
			return new B.EFormFieldDef { EFormFieldDefNum=num,FieldType=B.EnumEFormFieldType.TextField,ValueLabel=label,DbLink="",PickListVis="",PickListDb="",ConditionalParent="",
				ConditionalValue="",ReportableName="" };
		}

		private static B.LanguagePat Translation(long num,string text) {
			return new B.LanguagePat { EFormFieldDefNum=num,Language="spa",Translation=text };
		}

		private EFormDefRead StoredEFormDef() {
			B.EFormDef eFormDef=new B.EFormDef { Description="History",ListEFormFieldDefs=new List<B.EFormFieldDef> { EFieldDef("Name",-1),EFieldDef("Phone",-2) } };
			new EFormDefWindowSave(0,"").Save(eFormDef,new List<B.LanguagePat> { Translation(-1,"Nombre") });
			_kit.TakeRequests();
			EFormDefRead eFormDefRead=LayoutSaves.ReadEFormDef(eFormDef.EFormDefNum);
			_kit.TakeRequests();
			return eFormDefRead;
		}

		[TestMethod]
		public void TheDesignersDraft_StoresNothing_AndSaveSendsTheFormWithItsTranslations() {
			EFormDefRead eFormDefRead=StoredEFormDef();
			B.EFormDef eFormDef=eFormDefRead.EFormDef;
			long numName=eFormDef.ListEFormFieldDefs[0].EFormFieldDefNum;
			using(EFormDefDraft eFormDefDraft=EFormDefDraft.Open(eFormDefRead.ListLanguagePats)) {
				B.EFormFieldDef eFormFieldDefNew=EFieldDef("City");
				B.EFormFieldDefs.Insert(eFormFieldDefNew);
				Assert.IsTrue(eFormFieldDefNew.EFormFieldDefNum<0);
				eFormDefDraft.SetTranslation(eFormFieldDefNew.EFormFieldDefNum,"spa","Ciudad");
				B.EFormFieldDef eFormFieldDefGone=EFieldDef("Gone");
				B.EFormFieldDefs.Insert(eFormFieldDefGone);
				eFormDefDraft.SetTranslation(eFormFieldDefGone.EFormFieldDefNum,"spa","Nada");
				B.EFormFieldDefs.Delete(eFormFieldDefGone.EFormFieldDefNum);
				Assert.AreEqual("Nombre",B.LanguagePats.GetForEFormFieldDef(numName).Single().Translation);
				_kit.AssertRequests();
				eFormDef.ListEFormFieldDefs.RemoveAt(1);
				eFormDef.ListEFormFieldDefs.Insert(0,eFormFieldDefNew);
				new EFormDefWindowSave(eFormDef.EFormDefNum,eFormDefRead.ETag).Save(eFormDef,eFormDefDraft.GetAll());
			}
			JsonArray jsonArrayFields=_kit.GetBody()["Fields"]!.AsArray();
			_kit.AssertRequests("POST /eformdefs/Save");
			Assert.IsFalse(jsonArrayFields[0]!.AsObject().ContainsKey("EFormFieldDefNum"));
			Assert.AreEqual("Ciudad",(string?)jsonArrayFields[0]!["Translations"]![0]!["Translation"]);
			Assert.AreEqual(numName,(long)jsonArrayFields[1]!["EFormFieldDefNum"]!);
			Assert.AreEqual("Nombre",(string?)jsonArrayFields[1]!["Translations"]![0]!["Translation"]);
			Assert.IsNull(EFormDefDraft.Current);
			Assert.IsTrue(eFormDef.ListEFormFieldDefs.All(x => x.EFormFieldDefNum>0));
		}

		[TestMethod]
		public void SavedElsewhereSinceTheDesignerOpened_IsRefused() {
			EFormDefRead eFormDefRead=StoredEFormDef();
			_kit.Api.Documents["/eformdefs/"+eFormDefRead.EFormDef.EFormDefNum+"/Whole"]["EFormDef"]!["Description"]="Theirs";
			eFormDefRead.EFormDef.Description="Mine";
			ApiPreconditionFailedException ex=Assert.ThrowsExactly<ApiPreconditionFailedException>(
				() => new EFormDefWindowSave(eFormDefRead.EFormDef.EFormDefNum,eFormDefRead.ETag).Save(eFormDefRead.EFormDef,eFormDefRead.ListLanguagePats));
			StringAssert.Contains(ex.Message,LayoutSaves.WhatEFormDef);
		}

		[TestMethod]
		public void ALostAnswer_OfANewForm_MakesNoSecond() {
			B.EFormDef eFormDef=new B.EFormDef { Description="History",ListEFormFieldDefs=new List<B.EFormFieldDef> { EFieldDef("Name",-1) } };
			EFormDefWindowSave eFormDefWindowSave=new EFormDefWindowSave(0,"");
			_kit.Api.CountAnswersToLose=2;
			Assert.ThrowsExactly<ApiUnavailableException>(() => eFormDefWindowSave.Save(eFormDef,new List<B.LanguagePat>()));
			eFormDef.Description="History 2";
			eFormDefWindowSave.Save(eFormDef,new List<B.LanguagePat> { Translation(-1,"Nombre") });
			Assert.AreEqual(1,_kit.Api.Documents.Count);
			Assert.AreEqual("History 2",(string?)_kit.Api.Documents.Values.Single()["EFormDef"]!["Description"]);
		}

		[TestMethod]
		public void ImportedForms_GoTogether_WithTheirFilesNames_AndTakeTheNameTheyGot() {
			List<B.EFormDef> listEFormDefs=new List<B.EFormDef> { new B.EFormDef { Description="History",ListEFormFieldDefs=new List<B.EFormFieldDef> { EFieldDef("Name",5) } } };
			Assert.AreEqual(1,LayoutSaves.AddEFormDefs(listEFormDefs,isOnlyIfNone:false,new List<string> { "history.xml" }));
			JsonObject body=_kit.GetBody();
			_kit.AssertRequests("POST /eformdefs/SaveNew");
			Assert.AreEqual("history.xml",(string?)body["EFormDefs"]![0]!["FileName"]);
			Assert.IsFalse(body["EFormDefs"]![0]!["Fields"]![0]!.AsObject().ContainsKey("EFormFieldDefNum"));
			Assert.IsFalse(body.ContainsKey("OnlyIfNone"));
			Assert.AreEqual("History (2)",listEFormDefs[0].Description);
		}

		[TestMethod]
		public void ADirectWriter_StopsWhileTheAreaIsOn() {
			foreach(Action action in new Action[] { () => B.SheetDefs.Update(new B.SheetDef()),() => B.SheetDefs.InsertOrUpdate(new B.SheetDef { SheetDefNum=5 }),
				() => B.SheetFieldDefs.Delete(1),() => B.EFormDefs.Insert(new B.EFormDef()),() => B.EFormDefs.Update(new B.EFormDef()),() => B.EFormDefs.Delete(1),
				() => B.EFormFieldDefs.Insert(EFieldDef("x")),() => B.EFormFieldDefs.Update(EFieldDef("x")),() => B.EFormFieldDefs.Delete(1) })
			{
				StringAssert.Contains(Assert.ThrowsExactly<InvalidOperationException>(action).Message,"OpenPMS API");
			}
			_kit.AssertRequests();
		}
		#endregion eForm layouts
	}
}
