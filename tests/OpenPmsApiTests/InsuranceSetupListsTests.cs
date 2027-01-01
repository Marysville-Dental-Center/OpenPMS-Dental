// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, sections 3.9 to 3.13 and S19 to S26): discount plans, verification, the blue book's rules, claim forms, filing codes,
// coverage categories, payer IDs and clearinghouses once insurance setup is routed, against the fake API: the request, the rows afterwards, a refusal. A clearinghouse's
// password is synthetic, goes only when it was changed, and is in no log and no message. Fictional patients and carriers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using BPROCTests;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.InsuranceSetup;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class InsuranceSetupListsTests {
		private const string PASSWORD="synthetic-secret-1";
		private const string PASSWORD_CLINIC="synthetic-secret-2";
		private InsuranceKit _kit=null!;

		[TestInitialize]
		public void TestInitialize() {
			_kit=new InsuranceKit();
		}

		[TestCleanup]
		public void TestCleanup() {
			_kit.Dispose();
		}

		#region Discount plans
		[TestMethod]
		public void DiscountPlan_IsSavedAndMerged() {
			DiscountPlan discountPlan=InsuranceKit.Filled(new DiscountPlan { Description="Example Club",FeeSchedNum=4,DefNum=6 });
			DiscountPlans.Insert(discountPlan);
			Assert.AreNotEqual(0,discountPlan.DiscountPlanNum);
			discountPlan.PlanNote="Synthetic note.";
			DiscountPlans.Update(discountPlan);
			Assert.AreEqual("{\"PlanNote\":\"Synthetic note.\"}",_kit.GetBody());
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.MergeDiscountPlans,"{}");
			_kit.TakeRequests();
			DiscountPlans.MergeTwoPlans(new DiscountPlan { DiscountPlanNum=1 },new DiscountPlan { DiscountPlanNum=2 });
			_kit.AssertRequests("POST /discountplans/1/Merge");
			Assert.AreEqual("{\"FromDiscountPlanNum\":2}",listBodies.Single().ToJsonString());
			_kit.Lists.RefusalNext=InsuranceKit.NotThere("FromDiscountPlanNum");
			InsuranceKit.AssertGone("discount plans",Assert.Throws<ApiException>(() => DiscountPlans.MergeTwoPlans(new DiscountPlan { DiscountPlanNum=1 },new DiscountPlan { DiscountPlanNum=2 })));
		}

		[TestMethod]
		public void PatientsDiscountPlan_IsSavedWithThePlansNote_AndDropped() {
			DiscountPlanSub discountPlanSub=new DiscountPlanSub { DiscountPlanNum=1,PatNum=10,DateEffective=new DateTime(2026,1,1),SubNote="Subscriber.",IsNew=true };
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SaveDiscountPlanSub,InsuranceKit.ToJson(new DiscountPlanSub { DiscountSubNum=71,DiscountPlanNum=1,PatNum=10 }).ToJsonString());
			DiscountPlanCalls.SaveSub(discountPlanSub,"Plan.");
			Assert.AreEqual("{\"DateEffective\":\"2026-01-01\",\"DiscountPlanNum\":1,\"PatNum\":10,\"PlanNote\":\"Plan.\",\"SubNote\":\"Subscriber.\"}",InsuranceKit.Sorted(listBodies.Single()));
			Assert.AreEqual((71L,false),(discountPlanSub.DiscountSubNum,discountPlanSub.IsNew));
			_kit.TakeRequests();
			listBodies=_kit.Serve(ApiOperations.DropDiscountPlanSub);
			DiscountPlanSubs.DropForInsurance(discountPlanSub);
			_kit.AssertRequests("POST /discountplansubs/71/Drop");
			Assert.AreEqual("{\"ForInsurance\":true}",listBodies.Single().ToJsonString(),"All of the patient's, with their notes, and the entry says that it was automatic.");
			DiscountPlanCalls.DropSub(71,isNoteKept:true,"Typed, not saved.");
			Assert.AreEqual("{\"SaveNote\":true,\"SubNote\":\"Typed, not saved.\"}",InsuranceKit.Sorted(listBodies[1]));
			DiscountPlanCalls.DropSub(71,isNoteKept:false,"Not to keep.");
			Assert.AreEqual("{\"SaveNote\":false}",listBodies[2].ToJsonString());
			_kit.Lists.RefusalNext=new FakeSetupListsApi.Refusal(404,"not_found","No such item.");
			DiscountPlanSubs.DropForInsurance(discountPlanSub);//adding insurance dropped it
			_kit.Lists.RefusalNext=InsuranceKit.Refused(403,"forbidden","");
			Assert.Throws<ApiException>(() => DiscountPlanCalls.DropSub(71,false));
		}

		private const string PATH_SUB="/discountplansubs/71";

		private void StoreSub(DiscountPlanSub discountPlanSub,string planNote="Plan.") {
			JsonObject jsonObject=InsuranceKit.ToJson(discountPlanSub);
			jsonObject["DiscountPlan"]=InsuranceKit.ToJson(new DiscountPlan { DiscountPlanNum=discountPlanSub.DiscountPlanNum,Description="Example Club "+discountPlanSub.DiscountPlanNum,PlanNote=planNote });
			jsonObject["PatientName"]=new JsonObject { ["PatNum"]=10,["LName"]="Sampleton",["FName"]="Dora",["Preferred"]="",["MiddleI"]="" };
			_kit.Lists.Documents[PATH_SUB]=jsonObject;
		}

		private static DiscountPlanSub MakeSub(Action<DiscountPlanSub>? action=null) {
			DiscountPlanSub discountPlanSub=new DiscountPlanSub { DiscountSubNum=71,DiscountPlanNum=1,PatNum=10,DateEffective=new DateTime(2026,1,1),SubNote="Subscriber." };
			action?.Invoke(discountPlanSub);
			return discountPlanSub;
		}

		///<summary>The plan, its dates and the patient's note, each by itself: what only a colleague changed since the window read it stays theirs, what both changed is refused. The later save won without a word.</summary>
		[TestMethod]
		public void PatientsDiscountPlan_ChangedByTwo_LosesNothing() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SaveDiscountPlanSub,InsuranceKit.ToJson(MakeSub()).ToJsonString());
			string dateTerm=new DateTime(2026,12,31).ToShortDateString();
			foreach((string name,Action<DiscountPlanSub> actionTheirs,Action<DiscountPlanSub> actionMine,string? planNote,string expected) in new (string,Action<DiscountPlanSub>,Action<DiscountPlanSub>,string?,string)[] {
				("nobody else",x => { },x => x.SubNote="Mine.",null,"{\"DateEffective\":\"2026-01-01\",\"DiscountPlanNum\":1,\"PatNum\":10,\"SubNote\":\"Mine.\"}"),
				("their dates",x => x.DateTerm=new DateTime(2026,12,31),x => x.SubNote="Mine.",null,
					"{\"DateEffective\":\"2026-01-01\",\"DateTerm\":\"2026-12-31\",\"DiscountPlanNum\":1,\"PatNum\":10,\"SubNote\":\"Mine.\"}"),
				("their note",x => x.SubNote="Theirs.",x => x.DateTerm=new DateTime(2027,1,31),null,
					"{\"DateEffective\":\"2026-01-01\",\"DateTerm\":\"2027-01-31\",\"DiscountPlanNum\":1,\"PatNum\":10,\"SubNote\":\"Theirs.\"}"),
				("their plan",x => x.DiscountPlanNum=2,x => x.SubNote="Mine.",null,"{\"DateEffective\":\"2026-01-01\",\"DiscountPlanNum\":2,\"PatNum\":10,\"SubNote\":\"Mine.\"}"),
				("the same note",x => x.SubNote="Same.",x => x.SubNote="Same.",null,"{\"DateEffective\":\"2026-01-01\",\"DiscountPlanNum\":1,\"PatNum\":10,\"SubNote\":\"Same.\"}"),
				("both notes",x => x.SubNote="Theirs.",x => x.SubNote="Mine.",null,"- Subscriber Note"),
				("both dates, one each",x => x.DateTerm=new DateTime(2026,12,31),x => x.DateEffective=new DateTime(2026,2,1),null,"- Effective Dates: "),
				("both plans",x => x.DiscountPlanNum=2,x => x.DiscountPlanNum=3,null,"- Discount Plan: Example Club 2 now"),
				("their plan, and the note of the plan before",x => x.DiscountPlanNum=2,x => { },"Typed.","- Discount Plan") })
			{
				StoreSub(MakeSub(actionTheirs));
				listBodies.Clear();
				_kit.TakeRequests();
				DiscountPlanSub discountPlanSub=MakeSub(actionMine);
				void Save() => DiscountPlanCalls.SaveSub(discountPlanSub,planNote,MakeSub(),"Plan.");
				if(expected.StartsWith("{")) {
					Save();
					Assert.AreEqual(expected,InsuranceKit.Sorted(listBodies.Single()),name);
					_kit.AssertRequests("GET "+PATH_SUB,"POST /discountplansubs/Save");
					continue;
				}
				string text=InsuranceCalls.GetUserText(Assert.ThrowsExactly<ApiPreconditionFailedException>(Save,name));
				StringAssert.Contains(text,expected,name);
				StringAssert.Contains(text,"discount plan was changed on another computer",name);
				Assert.IsFalse(text.Contains("Theirs.") || text.Contains("Mine."),"What a note says is in the window.");
				Assert.AreEqual(!name.StartsWith("both dates"),!text.Contains(dateTerm),name);
				Assert.AreEqual(0,listBodies.Count,name);
			}
			//the plan's own note, which other patients have too
			StoreSub(MakeSub(),planNote:"Theirs.");
			StringAssert.Contains(InsuranceCalls.GetUserText(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => DiscountPlanCalls.SaveSub(MakeSub(),"Typed.",MakeSub(),"Plan."))),"- Plan Note");
			//taken off the plan
			_kit.Lists.Delete(PATH_SUB);
			StringAssert.Contains(InsuranceCalls.GetUserText(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => DiscountPlanCalls.SaveSub(MakeSub(),null,MakeSub(),"Plan."))),"took this patient off the discount plan");
			Assert.AreEqual(0,listBodies.Count);
		}

		///<summary>The first save was done, and its answer is lost: the same one goes again without a look at what is stored, and after a further change the window's own save is not taken for a colleague's.</summary>
		[TestMethod]
		public void PatientsDiscountPlan_AfterNoAnswer_IsSentAgainFirst() {
			_kit.Lists.Serve(ApiOperations.SaveDiscountPlanSub,call => {
				StoreSub(MakeSub(x => x.SubNote=(string)call.Body["SubNote"]!));
				return InsuranceKit.ToJson(MakeSub());
			});
			StoreSub(MakeSub());
			DiscountPlanSub discountPlanSub=MakeSub(x => x.SubNote="First.");
			void Save() => DiscountPlanCalls.SaveSub(discountPlanSub,null,MakeSub(),"Plan.");
			foreach(string note in new[] { "First.","Second." }) {
				discountPlanSub.SubNote="First.";
				StoreSub(MakeSub());
				_kit.Lists.CountAnswersToLose=10;
				Assert.ThrowsExactly<ApiUnavailableException>(Save);
				_kit.Lists.CountAnswersToLose=0;
				_kit.TakeRequests();
				discountPlanSub.SubNote=note;
				Save();
				if(note=="First.") {
					_kit.AssertRequests("POST /discountplansubs/Save");
				}
				else {
					_kit.AssertRequests("GET "+PATH_SUB,"POST /discountplansubs/Save");
				}
				Assert.AreEqual(note,(string?)_kit.Lists.Documents[PATH_SUB]["SubNote"]);
			}
		}

		///<summary>A first try took over a colleague's dates, and its answer is lost: what is stored then is still theirs, not this window's.</summary>
		[TestMethod]
		public void PatientsDiscountPlan_WhatALostTryTookOver_StaysTheirs() {
			_kit.Lists.Serve(ApiOperations.SaveDiscountPlanSub,call => {
				StoreSub(MakeSub(x => {
					x.SubNote=(string)call.Body["SubNote"]!;
					x.DateTerm=call.Body["DateTerm"]==null ? DateTime.MinValue : DateTime.Parse((string)call.Body["DateTerm"]!,System.Globalization.CultureInfo.InvariantCulture);
				}));
				JsonObject jsonObject=(JsonObject)_kit.Lists.Documents[PATH_SUB].DeepClone();
				jsonObject.Remove("DiscountPlan");
				jsonObject.Remove("PatientName");
				return jsonObject;
			});
			StoreSub(MakeSub(x => x.DateTerm=new DateTime(2026,12,31)));
			DiscountPlanSub discountPlanSub=MakeSub(x => x.SubNote="First.");
			void Save() => DiscountPlanCalls.SaveSub(discountPlanSub,null,MakeSub(),"Plan.");
			_kit.Lists.CountAnswersToLose=10;
			Assert.ThrowsExactly<ApiUnavailableException>(Save);
			_kit.Lists.CountAnswersToLose=0;
			discountPlanSub.SubNote="Second.";
			Save();
			Assert.AreEqual("{\"DateEffective\":\"2026-01-01\",\"DateTerm\":\"2026-12-31\",\"DiscountPlanNum\":1,\"PatNum\":10,\"SubNote\":\"Second.\"}",InsuranceKit.Sorted(_kit.GetBody()));
			Assert.AreEqual((new DateTime(2026,12,31),"Second."),(discountPlanSub.DateTerm,discountPlanSub.SubNote),"The module behind the window shows what is stored.");
		}

		///<summary>The API changes the plan that the patient has: a new one would write over what a colleague gave them since the window opened. The window's own, whose answer is lost, is no colleague's.</summary>
		[TestMethod]
		public void PatientsNewDiscountPlan_DoesNotReplaceAColleagues() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SaveDiscountPlanSub,InsuranceKit.ToJson(MakeSub()).ToJsonString());
			DiscountPlanSub MakeNew() => MakeSub(x => { x.DiscountSubNum=0; x.IsNew=true; });
			DiscountPlanSub discountPlanSub=MakeNew();
			_kit.Lists.CountAnswersToLose=10;
			Assert.ThrowsExactly<ApiUnavailableException>(() => DiscountPlanCalls.SaveSub(discountPlanSub,null));
			_kit.Lists.CountAnswersToLose=0;
			_kit.Add(MakeSub(x => x.DiscountSubNum=0));//what that try stored
			discountPlanSub.SubNote="Second.";
			DiscountPlanCalls.SaveSub(discountPlanSub,null);
			Assert.AreEqual("Second.",(string?)listBodies.Last()["SubNote"]);
			listBodies.Clear();
			StringAssert.Contains(InsuranceCalls.GetUserText(Assert.ThrowsExactly<ApiPreconditionFailedException>(() => DiscountPlanCalls.SaveSub(MakeNew(),null))),"gave this patient a discount plan");
			Assert.AreEqual(0,listBodies.Count);
		}
		#endregion Discount plans

		#region Verification and the blue book
		[TestMethod]
		public void Verifications_AreAssignedTogether_AndVerified() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.AssignInsVerifies,"{\"Count\":2}");
			InsVerify insVerify=new InsVerify { InsVerifyNum=51,AptNum=600 };
			VerifyCalls.Assign(new[] { insVerify,null,new InsVerify { InsVerifyNum=52 },insVerify },userNum:0,note:"Synthetic.");
			Assert.AreEqual("{\"InsVerifyNums\":[51,52],\"Note\":\"Synthetic.\",\"UserNum\":0}",InsuranceKit.Sorted(listBodies.Single()));
			VerifyCalls.Assign(new InsVerify?[] { null },userNum:7);
			Assert.AreEqual(1,listBodies.Count,"Nothing to assign.");
			_kit.TakeRequests();
			_kit.Serve(ApiOperations.VerifyInsVerify,"{}");
			VerifyCalls.Verify(insVerify,appointmentScheduledDays:7,patientEnrollmentDays:30,benefitEligibilityDays:0);
			Assert.AreEqual("{\"AppointmentScheduledDays\":7,\"AptNum\":600,\"BenefitEligibilityDays\":0,\"PatientEnrollmentDays\":30}",InsuranceKit.Sorted(_kit.GetBody()));
			_kit.AssertRequests("POST /insverifies/51/Verify");
			_kit.Serve(ApiOperations.ClearExpiredInsVerifies,"{\"Count\":0}");
			InsVerifies.CleanupInsVerifyRows(DateTime.Today,DateTime.Today,DateTime.Today);
			_kit.AssertRequests("POST /insverifies/ClearExpired");
			_kit.Lists.RefusalNext=InsuranceKit.Refused(403,"forbidden","");
			InsVerifies.CleanupInsVerifyRows(DateTime.Today,DateTime.Today,DateTime.Today);//the list opens all the same
		}

		[TestMethod]
		public void BlueBook_ItsSettingsAndRulesInOrder_InOneRequest() {
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.SaveInsBlueBookRules,"{\"PlanCount\":6,\"Rules\":[]}");
			JsonObject MakeBody(int ucrFeePercent,int allowedFeeMethod=0) => InsuranceListCalls.ToBody(new BlueBookSettings { UcrFeePercent=ucrFeePercent,AllowedFeeMethod=allowedFeeMethod },
				new[] { new InsBlueBookRule { InsBlueBookRuleNum=1 },new InsBlueBookRule { InsBlueBookRuleNum=2 } });
			long count=InsuranceListCalls.SaveBlueBook(new object(),new BlueBookSettings { AllowedFeeSchedsAutomate=AllowedFeeSchedsAutomate.LegacyBlueBook,UcrFeePercent=80,IsGenerating=true },
				new[] { new InsBlueBookRule { InsBlueBookRuleNum=2,LimitValue=3,LimitType=InsBlueBookRuleLimitType.Years },new InsBlueBookRule { InsBlueBookRuleNum=1 } },MakeBody(100),() => MakeBody(100,allowedFeeMethod:2));
			Assert.AreEqual(6,count);
			JsonObject body=listBodies.Single();
			CollectionAssert.AreEqual(new[] { 2L,1L },body["Rules"]!.AsArray().Select(x => (long)x!["InsBlueBookRuleNum"]!).ToList());
			Assert.AreEqual(("LegacyBlueBook",80,true),((string?)body["AllowedFeeSchedsAutomate"],(int)body["InsBlueBookUcrFeePercent"]!,(bool)body["GenerateAllowedFeeScheds"]!));
			Assert.AreEqual(2,(int)body["InsBlueBookAllowedFeeMethod"]!,"Somebody else's stays.");
			ApiFieldsChangedException ex=Assert.ThrowsExactly<ApiFieldsChangedException>(() => InsuranceListCalls.SaveBlueBook(new object(),new BlueBookSettings { UcrFeePercent=80 },
				new[] { new InsBlueBookRule { InsBlueBookRuleNum=1 },new InsBlueBookRule { InsBlueBookRuleNum=2 } },MakeBody(100),() => MakeBody(90)));
			Assert.AreEqual("InsBlueBookUcrFeePercent",ex.Stored.Single().Key);
		}
		#endregion Verification and the blue book

		#region Lists
		[TestMethod]
		public void CoverageCategories_AndTheirSpans() {
			CovCat covCat=InsuranceKit.Filled(new CovCat { Description="Example",DefaultPercent=80 });
			CovCats.Insert(covCat);
			CovCat covCatOld=covCat.Copy();
			covCat.IsHidden=true;
			CovCats.Update(covCat,covCatOld);
			Assert.AreEqual("{\"IsHidden\":true}",_kit.GetBody());
			CovSpan covSpan=new CovSpan { CovCatNum=covCat.CovCatNum,FromCode="D0100",ToCode="D0999" };
			CovSpans.Insert(covSpan);
			CovSpans.Delete(covSpan);
			Assert.IsNull(_kit.Get<CovSpan>(covSpan.CovSpanNum));
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ReorderCovCats);
			InsuranceListCalls.SwapCovCats(1,0,2,1);
			StringAssert.Contains(listBodies.Single().ToJsonString(),"\"CovCatNum\":1,\"CovOrder\":1");
			_kit.TakeRequests();
			_kit.Serve(ApiOperations.ResetCovCats);
			InsuranceListCalls.ResetCovCats();
			_kit.AssertRequests("POST /covcats/Reset");
		}

		[TestMethod]
		public void FilingCodes_InUse_AreRefusedInTheProgramsWords() {
			InsFilingCode insFilingCode=_kit.Add(new InsFilingCode { Descript="Example",EclaimCode="CI" });
			_kit.Rows.DictInUse[insFilingCode.InsFilingCodeNum]=new JsonArray(new JsonObject { ["kind"]="InsPlan",["num"]=5,["text"]="plan 5" });
			Assert.AreEqual("Already in use by insplans.",Assert.Throws<ApplicationException>(() => InsFilingCodes.Delete(insFilingCode.InsFilingCodeNum)).Message);
			InsFilingCodeSubtype insFilingCodeSubtype=_kit.Add(new InsFilingCodeSubtype { InsFilingCodeNum=insFilingCode.InsFilingCodeNum,Descript="Sub" });
			InsFilingCodeSubtype insFilingCodeSubtypeOld=insFilingCodeSubtype.Clone();
			insFilingCodeSubtype.Descript="Other";
			InsFilingCodeSubtypes.Update(insFilingCodeSubtype,insFilingCodeSubtypeOld);
			Assert.AreEqual("{\"Descript\":\"Other\"}",_kit.GetBody());
			_kit.TakeRequests();
			InsFilingCodeSubtypes.DeleteForInsFilingCode(insFilingCode.InsFilingCodeNum);//they go with their code
			_kit.AssertRequests();
			_kit.Rows.DictInUse.Clear();
			InsFilingCodes.Delete(insFilingCode.InsFilingCodeNum);
			Assert.IsNull(_kit.Get<InsFilingCode>(insFilingCode.InsFilingCodeNum));
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ReorderInsFilingCodes);
			List<InsFilingCode> listInsFilingCodes=new List<InsFilingCode> { new InsFilingCode { InsFilingCodeNum=1,ItemOrder=0 },new InsFilingCode { InsFilingCodeNum=2,ItemOrder=5 } };
			InsuranceListCalls.SetFilingCodeOrder(listInsFilingCodes);
			Assert.AreEqual((1,1),(listBodies.Count,listInsFilingCodes[1].ItemOrder));
			Assert.IsFalse(listBodies[0].ToJsonString().Contains("\"InsFilingCodeNum\":1"),"Only what moves.");
		}

		///<summary>Edit Filing Code stores the subtype when its window closes with OK, as Delete does too. A deleted one was stored again: "Not found", and the list kept it.</summary>
		[TestMethod]
		public void FilingCodesSubtype_DeletedInItsWindow_IsNotStoredAfterwards() {
			InsFilingCodeSubtype insFilingCodeSubtype=_kit.Add(new InsFilingCodeSubtype { InsFilingCodeNum=3,Descript="Sub" });
			long insFilingCodeSubtypeNum=insFilingCodeSubtype.InsFilingCodeSubtypeNum;
			Userod userod=Security.CurUser;
			WpfGalleryKit.RunSta(() => {
				Security.CurUser=userod;//it is the thread's own
				OpenPmsDental.FrmInsFilingCodeSubtypeEdit frmInsFilingCodeSubtypeEdit=new OpenPmsDental.FrmInsFilingCodeSubtypeEdit { InsFilingCodeSubtypeCur=insFilingCodeSubtype };
				insFilingCodeSubtype.Descript="Changed";
				frmInsFilingCodeSubtypeEdit.UpdateSubtype();
				Assert.AreEqual("Changed",(string?)_kit.Get<InsFilingCodeSubtype>(insFilingCodeSubtypeNum)!["Descript"]);
				frmInsFilingCodeSubtypeEdit.DeleteSubtype();
				Assert.IsNull(_kit.Get<InsFilingCodeSubtype>(insFilingCodeSubtypeNum));
				_kit.TakeRequests();
				frmInsFilingCodeSubtypeEdit.UpdateSubtype();
			});
			_kit.AssertRequests();
		}

		[TestMethod]
		public void PayerIds_OfAConnection_AndMedicaid() {
			ElectID electID=InsuranceKit.Filled(new ElectID { PayorID="00001",CarrierName="Example Dental" });
			ElectIDs.Insert(electID);
			ElectID electIDOld=electID.Copy();
			electID.IsMedicaid=true;
			Assert.IsTrue(ElectIDs.Update(electID,electIDOld));
			Assert.AreEqual("{\"IsMedicaid\":true}",_kit.GetBody());
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.UpsertElectIDs,"{\"Created\":1,\"Updated\":0}");
			InsuranceListCalls.UpsertElectIDs("EDS",new[] { new UpsertElectIDsRequestPayersItem { PayorID="00002",CarrierName="Another",Attributes="" } });
			InsuranceListCalls.UpsertElectIDs("EDS",Array.Empty<UpsertElectIDsRequestPayersItem>());
			Assert.AreEqual("EDS",(string?)listBodies.Single()["Source"]);
			listBodies=_kit.Serve(ApiOperations.MarkElectIDsMedicaid,"{\"Created\":0,\"Updated\":0}");
			Assert.IsFalse(InsuranceListCalls.MarkMedicaid(9,new[] { "00001" },"Example Dental",true),"Nothing changed, so the list is not read again.");
			Assert.AreEqual("{\"IsMedicaid\":true,\"PayerIds\":[\"00001\"],\"PayerName\":\"Example Dental\",\"PayerNum\":9}",InsuranceKit.Sorted(listBodies.Single()));
		}
		#endregion Lists

		#region Claim forms
		private static ClaimForm MakeClaimForm() {
			return new ClaimForm { ClaimFormNum=12,Description="Example Form",FontName="Arial",FontSize=9,UniqueID="",Width=850,Height=1100,
				Items=new List<ClaimFormItem> { InsuranceKit.Filled(new ClaimFormItem { ClaimFormItemNum=31,ClaimFormNum=12,FieldName="PatientName",XPos=10,YPos=20,Width=100,Height=14 }) } };
		}

		///<summary>The fields' own windows keep their edits in memory; the form's Save sends the form with all of them.</summary>
		[TestMethod]
		public void ClaimForm_IsSavedWithItsFields_AndAChangeElsewhereIsRefused() {
			ClaimForm claimForm=MakeClaimForm();
			List<JsonObject> listBodies=new List<JsonObject>();
			_kit.Lists.Serve(ApiOperations.SaveClaimForm,call => {
				listBodies.Add(call.Body);
				return new JsonObject { ["ClaimFormNum"]=(long?)call.Body["ClaimFormNum"]??77 };
			},call => call.Body["ClaimFormNum"]==null ? "" : "/claimforms/12/Whole");
			ClaimForms.Insert(claimForm,includeClaimFormItems:true);
			Assert.AreEqual(77,claimForm.ClaimFormNum);
			Assert.IsTrue(listBodies[0]["ClaimFormNum"]==null && listBodies[0]["Items"]![0]!["ClaimFormItemNum"]==null,"A copy: everything is new.");
			_kit.Lists.Documents["/claimforms/12/Whole"]=(JsonObject)listBodies[0].DeepClone();
			_kit.Lists.Documents["/claimforms/12/Whole"]["ClaimFormNum"]=12;
			_kit.Lists.Documents["/claimforms/12/Whole"]["Items"]![0]!["ClaimFormItemNum"]=31;
			claimForm=MakeClaimForm();
			claimForm.Items.Add(InsuranceKit.Filled(new ClaimFormItem { FieldName="PatientDOB",XPos=5.5f }));
			ClaimFormCalls.Save(claimForm,MakeClaimForm());
			Assert.AreEqual((2,31L,"PatientDOB"),(listBodies[1]["Items"]!.AsArray().Count,(long)listBodies[1]["Items"]![0]!["ClaimFormItemNum"]!,(string?)listBodies[1]["Items"]![1]!["FieldName"]));
			_kit.Lists.Documents["/claimforms/12/Whole"]["Description"]="Changed elsewhere";
			Assert.Throws<ApiPreconditionFailedException>(() => ClaimFormCalls.Save(claimForm,MakeClaimForm()));
			Assert.AreEqual(2,listBodies.Count);
		}

		[TestMethod]
		public void ClaimForm_InUse_IsNotDeleted_AndIsReassigned() {
			_kit.Lists.Documents["/claimforms/12/Whole"]=new JsonObject { ["ClaimFormNum"]=12 };
			_kit.Lists.Serve(ApiOperations.DeleteClaimForm,call => null,call => "/claimforms/12/Whole");
			_kit.Lists.RefusalNext=InsuranceKit.Refused(409,"in_use","Claim form is already in use.");
			Assert.IsFalse(ClaimForms.Delete(new ClaimForm { ClaimFormNum=12 }));
			Assert.IsTrue(ClaimForms.Delete(new ClaimForm { ClaimFormNum=12 }));
			List<JsonObject> listBodies=_kit.Serve(ApiOperations.ReassignClaimForm,"{\"PlanCount\":4}");
			Assert.AreEqual(4,ClaimForms.Reassign(12,13));
			Assert.AreEqual("{\"ToClaimFormNum\":13}",listBodies.Single().ToJsonString());
		}
		#endregion Claim forms

		#region Clearinghouses
		private static Clearinghouse MakeClearinghouse(long clinicNum,string password) {
			return new Clearinghouse { ClearinghouseNum=clinicNum==0 ? 14 : 15,HqClearinghouseNum=14,ClinicNum=clinicNum,Description="Example Clearinghouse",LoginID="login",Password=password,
				Eformat=ElectronicClaimFormat.x837D_5010_dental };
		}

		private List<JsonObject> ServeClearinghouse() {
			List<JsonObject> listBodies=new List<JsonObject>();
			_kit.Lists.Serve(ApiOperations.SaveClearinghouse,call => {
				listBodies.Add(call.Body);
				return new JsonObject { ["ClearinghouseNum"]=14 };
			},call => call.Body["ClearinghouseNum"]==null ? "" : "/clearinghouses/14/Edit");
			return listBodies;
		}

		[TestMethod]
		public void Clearinghouse_APasswordGoesOnlyWhenItWasChanged() {
			List<JsonObject> listBodies=ServeClearinghouse();
			Clearinghouse clearinghouse=MakeClearinghouse(0,PASSWORD);
			ClearinghouseCalls.Save(clearinghouse,new Clearinghouse(),new List<Clearinghouse> { MakeClearinghouse(1,"") },new List<Clearinghouse>(),isNew:true);
			Assert.AreEqual((PASSWORD,14L),((string?)listBodies[0]["Password"],clearinghouse.ClearinghouseNum));
			Assert.IsFalse(listBodies[0]["Clinics"]![0]!.AsObject().ContainsKey("Password"));
			JsonObject stored=(JsonObject)listBodies[0].DeepClone();
			stored.Remove("Password");//no answer has it
			stored["ClearinghouseNum"]=14;
			_kit.Lists.Documents["/clearinghouses/14/Edit"]=stored;
			//The login alone
			Clearinghouse clearinghouseNew=MakeClearinghouse(0,PASSWORD);
			clearinghouseNew.LoginID="login2";
			List<Clearinghouse> listClinicsOld=new List<Clearinghouse> { MakeClearinghouse(1,PASSWORD_CLINIC) };
			ClearinghouseCalls.Save(clearinghouseNew,MakeClearinghouse(0,PASSWORD),new List<Clearinghouse> { MakeClearinghouse(1,PASSWORD_CLINIC) },listClinicsOld,isNew:false);
			Assert.IsFalse(listBodies[1].ToJsonString().Contains("Password"));
			//A clinic's password alone
			ClearinghouseCalls.Save(MakeClearinghouse(0,PASSWORD),MakeClearinghouse(0,PASSWORD),new List<Clearinghouse> { MakeClearinghouse(1,"synthetic-secret-3") },listClinicsOld,isNew:false);
			Assert.AreEqual("synthetic-secret-3",(string?)listBodies[2]["Clinics"]![0]!["Password"]);
			Assert.IsFalse(listBodies[2].ContainsKey("Password"));
		}

		///<summary>What is left out of the answer is not taken for somebody else's change, and goes only when the person changed it.</summary>
		[TestMethod]
		public void Clearinghouse_WhatIsLeftOutOfTheAnswer_IsNeitherComparedNorSentBack() {
			List<JsonObject> listBodies=ServeClearinghouse();
			static Clearinghouse Make(long clinicNum) {
				Clearinghouse clearinghouseMade=MakeClearinghouse(clinicNum,"");
				(clearinghouseMade.SenderTIN,clearinghouseMade.ISA02,clearinghouseMade.ISA04)=("123456789","A","B");
				return clearinghouseMade;
			}
			static List<Clearinghouse> MakeClinics() => new List<Clearinghouse> { Make(1) };
			ClearinghouseCalls.Save(Make(0),new Clearinghouse(),MakeClinics(),new List<Clearinghouse>(),isNew:true);
			JsonObject stored=(JsonObject)listBodies[0].DeepClone();
			stored["ClearinghouseNum"]=14;
			foreach(JsonObject jsonObject in new[] { stored,stored["Clinics"]![0]!.AsObject() }) {
				foreach(string column in ApiLeftOut.GetColumns(typeof(Clearinghouse))) {
					jsonObject.Remove(column);
				}
			}
			_kit.Lists.Documents["/clearinghouses/14/Edit"]=stored;
			//Nothing changed; then the description alone
			ClearinghouseCalls.Save(Make(0),Make(0),MakeClinics(),MakeClinics(),isNew:false);
			Assert.AreEqual(1,listBodies.Count);
			Clearinghouse clearinghouse=Make(0);
			clearinghouse.Description="Changed";
			ClearinghouseCalls.Save(clearinghouse,Make(0),MakeClinics(),MakeClinics(),isNew:false);
			foreach(string column in ApiLeftOut.GetColumns(typeof(Clearinghouse))) {
				Assert.IsFalse(listBodies[1].ToJsonString().Contains("\""+column+"\""),column);
			}
			//The number that the person typed, the practice's and a clinic's, and nothing else of what is left out
			clearinghouse=Make(0);
			clearinghouse.SenderTIN="987654321";
			List<Clearinghouse> listClinics=MakeClinics();
			listClinics[0].SenderTIN="111222333";
			ClearinghouseCalls.Save(clearinghouse,Make(0),listClinics,MakeClinics(),isNew:false);
			Assert.AreEqual(("987654321","111222333"),((string?)listBodies[2]["SenderTIN"],(string?)listBodies[2]["Clinics"]![0]!["SenderTIN"]));
			Assert.IsFalse(listBodies[2].ToJsonString().Contains("ISA02"));
			//Somebody else's change of what the answer has is still seen
			stored["Description"]="Changed elsewhere";
			Assert.Throws<ApiPreconditionFailedException>(() => ClearinghouseCalls.Save(clearinghouse,Make(0),MakeClinics(),MakeClinics(),isNew:false));
			Assert.AreEqual(3,listBodies.Count);
		}

		[TestMethod]
		public void Clearinghouse_NoPasswordInALogOrAMessage() {
			ServeClearinghouse();
			List<string> listTexts=new List<string>();
			foreach(FakeSetupListsApi.Refusal refusal in new[] { InsuranceKit.Refused(422,"validation_failed","The login is wrong."),InsuranceKit.Refused(500,"internal",""),
				new FakeSetupListsApi.Refusal(412,"precondition_failed","It changed.") })
			{
				_kit.Lists.RefusalNext=refusal;
				ApiException ex=Assert.Throws<ApiException>(() => ClearinghouseCalls.Save(MakeClearinghouse(0,PASSWORD),new Clearinghouse(),
					new List<Clearinghouse> { MakeClearinghouse(1,PASSWORD_CLINIC) },new List<Clearinghouse>(),isNew:true));
				listTexts.Add(ex+" "+ex.ToLogLine()+" "+InsuranceCalls.GetUserText(ex));
			}
			listTexts.AddRange(_kit.ListLog);
			Assert.IsTrue(listTexts.All(x => !x.Contains("synthetic-secret")));
		}

		///<summary>READS-SETUP: a clinic with a password of its own (1), one that uses the practice's (2). ISA05 is null, as an older row can have it.</summary>
		private void ServeStoredClearinghouse() {
			static JsonObject MakeShared(string loginID,bool hasPassword) {
				return new JsonObject { ["HasPassword"]=hasPassword,["LoginID"]=loginID,["ExportPath"]="C:\\Example\\"+loginID,["ResponsePath"]="",["ClientProgram"]="",["LocationID"]="L1",["SenderTIN"]="123456789",
					["SenderName"]="Example Dental",["SenderTelephone"]="5555550100",["IsClaimExportAllowed"]=true,["IsEraDownloadAllowed"]="DownloadAndReceive",["IsAttachmentSendAllowed"]=false,["EnableXConnect"]=true };
			}
			JsonObject jsonObject=MakeShared("login",true);
			foreach((string name,JsonNode? value) in new (string,JsonNode?)[] { ("ClearinghouseNum",14),("Description","Example Clearinghouse"),("Payors","EX001,EX002"),("Eformat","x837D_5010_dental"),
				("CommBridge","ClaimConnect"),("ModemPort",2),("ISA02",""),("ISA04","B"),("ISA05",null),("ISA07","ZZ"),("ISA08","EXAMPLE"),("ISA15","P"),("GS03","EXAMPLE"),("SeparatorData",""),("ISA16",""),
				("SeparatorSegment","") })
			{
				jsonObject[name]=value;
			}
			JsonObject jsonObjectOwn=MakeShared("clinic1",true);
			jsonObjectOwn["ClinicNum"]=1;
			JsonObject jsonObjectOther=MakeShared("clinic2",false);
			jsonObjectOther["ClinicNum"]=2;
			jsonObject["Clinics"]=new JsonArray(jsonObjectOwn,jsonObjectOther);
			_kit.Lists.Documents["/clearinghouses/14/Edit"]=jsonObject;
		}

		private static void ReadThroughTheApi(Action action) {
			ApiRouting.FuncIsReadRoutedOverride=x => x==ApiArea.InsuranceSetup;
			try {
				action();
			}
			finally {
				ApiRouting.FuncIsReadRoutedOverride=null;
			}
		}

		[TestMethod]
		public void EditClearinghouse_OpensWithOneCall_AndThePasswordsAreNotTold() {
			ServeStoredClearinghouse();
			(Clearinghouse clearinghouse,List<Clearinghouse> listClinics)=ClearinghouseCalls.GetEdit(14);
			_kit.AssertRequests("GET /clearinghouses/14/Edit");
			Assert.AreEqual((14L,14L,0L,"Example Clearinghouse","EX001,EX002",ElectronicClaimFormat.x837D_5010_dental,EclaimsCommBridge.ClaimConnect),(clearinghouse.ClearinghouseNum,clearinghouse.HqClearinghouseNum,
				clearinghouse.ClinicNum,clearinghouse.Description,clearinghouse.Payors,clearinghouse.Eformat,clearinghouse.CommBridge));
			Assert.AreEqual(((byte)2,"","B","","ZZ","EXAMPLE","P","login"),(clearinghouse.ModemPort,clearinghouse.ISA02,clearinghouse.ISA04,clearinghouse.ISA05,clearinghouse.ISA07,clearinghouse.ISA08,clearinghouse.ISA15,
				clearinghouse.LoginID));
			Assert.AreEqual((1L,14L,"clinic1","5555550100",EraBehaviors.DownloadAndReceive,true),(listClinics[0].ClinicNum,listClinics[0].HqClearinghouseNum,listClinics[0].LoginID,listClinics[0].SenderTelephone,
				listClinics[0].IsEraDownloadAllowed,listClinics[0].EnableXConnect));
			CollectionAssert.AreEqual(new[] { ClearinghouseCalls.PasswordNotTold,ClearinghouseCalls.PasswordNotTold,"" },new[] { clearinghouse.Password,listClinics[0].Password,listClinics[1].Password });
			Assert.AreEqual("",ClearinghouseCalls.GetPasswordShown(clearinghouse.Password));
			//A field that is missing is no empty one: the save would clear it
			_kit.Lists.Documents["/clearinghouses/14/Edit"].Remove("LocationID");
			Assert.Throws<ApiException>(() => ClearinghouseCalls.GetEdit(14));
		}

		///<summary>What the window makes of its password box, saved: untouched, typed, cleared, for the practice and for a clinic.</summary>
		[TestMethod]
		public void EditClearinghouse_ABlankPasswordBoxKeepsTheStoredOne() {
			ServeStoredClearinghouse();
			List<JsonObject> listBodies=ServeClearinghouse();
			void Save(string typedPractice,bool isClearedPractice,string typedClinic,bool isClearedClinic,string description) {
				(Clearinghouse clearinghouseOld,List<Clearinghouse> listClinicsOld)=ClearinghouseCalls.GetEdit(14);
				Clearinghouse clearinghouse=clearinghouseOld.Copy();
				clearinghouse.Description=description;
				List<Clearinghouse> listClinics=listClinicsOld.ConvertAll(x => x.Copy());
				listClinics[0].Password=ClearinghouseCalls.GetPasswordEntered(typedClinic,listClinicsOld[0].Password,clearinghouse.Password,isClinic:true,isClearedClinic);
				clearinghouse.Password=ClearinghouseCalls.GetPasswordEntered(typedPractice,clearinghouseOld.Password,null,isClinic:false,isClearedPractice);
				ClearinghouseCalls.Save(clearinghouse,clearinghouseOld,listClinics,listClinicsOld,isNew:false);
			}
			Save("",false,"",false,"Example Clearinghouse");
			Assert.AreEqual(0,listBodies.Count,"Nothing changed, nothing sent.");
			Save("",false,"",false,"Another name");
			Assert.IsFalse(listBodies[0].ToJsonString().Contains("Password"));
			Save(PASSWORD,false,"",true,"Another name");
			Assert.AreEqual((PASSWORD,""),((string?)listBodies[1]["Password"],(string?)listBodies[1]["Clinics"]![0]!["Password"]));
			Assert.IsFalse(listBodies[1]["Clinics"]![1]!.AsObject().ContainsKey("Password"));
			Save("",true,PASSWORD_CLINIC,false,"Another name");
			Assert.AreEqual(("",PASSWORD_CLINIC),((string?)listBodies[2]["Password"],(string?)listBodies[2]["Clinics"]![0]!["Password"]));
			Assert.IsTrue(listBodies.All(x => !x.ToJsonString().Contains("u0001")),"The mark is never sent.");
			//Today's way, with the passwords in the rows
			Assert.AreEqual("",ClearinghouseCalls.GetPasswordEntered(PASSWORD,PASSWORD_CLINIC,PASSWORD,isClinic:true,isCleared:false));
			Assert.AreEqual("",ClearinghouseCalls.GetPasswordEntered("",PASSWORD_CLINIC,PASSWORD,isClinic:true,isCleared:false));
			Assert.AreEqual(PASSWORD_CLINIC,ClearinghouseCalls.GetPasswordEntered(PASSWORD_CLINIC,"",PASSWORD,isClinic:true,isCleared:false));
			Assert.AreEqual("",ClearinghouseCalls.GetPasswordEntered("",PASSWORD,null,isClinic:false,isCleared:false));
		}

		///<summary>ISA02, ISA04 and the location ID, of which the answer says only that they are stored: neither shown nor compared nor sent back; typed or cleared by the person, they go.</summary>
		[TestMethod]
		public void EditClearinghouse_WhatIsStoredAndNotTold_StaysUnlessThePersonChangesIt() {
			ServeStoredClearinghouse();
			JsonObject stored=_kit.Lists.Documents["/clearinghouses/14/Edit"];
			foreach(string column in new[] { "ISA02","ISA04","LocationID" }) {
				stored.Remove(column);
			}
			(stored["HasISA02"],stored["HasISA04"],stored["HasLocationID"])=(true,false,true);
			JsonObject storedClinic=stored["Clinics"]![0]!.AsObject();
			storedClinic.Remove("LocationID");
			storedClinic["HasLocationID"]=true;
			JsonObject storedOther=stored["Clinics"]![1]!.AsObject();
			storedOther.Remove("LocationID");
			storedOther["HasLocationID"]=false;
			(Clearinghouse clearinghouse,List<Clearinghouse> listClinics)=ClearinghouseCalls.GetEdit(14);
			const string MARK=ClearinghouseCalls.PasswordNotTold;
			CollectionAssert.AreEqual(new[] { MARK,"",MARK,MARK,"" },new[] { clearinghouse.ISA02,clearinghouse.ISA04,clearinghouse.LocationID,listClinics[0].LocationID,listClinics[1].LocationID });
			List<JsonObject> listBodies=ServeClearinghouse();
			void Save(string description,(string typed,bool isCleared) isa02,(string typed,bool isCleared) location,(string typed,bool isCleared) locationClinic) {
				(Clearinghouse clearinghouseOld,List<Clearinghouse> listClinicsOld)=ClearinghouseCalls.GetEdit(14);
				Clearinghouse clearinghouseNew=clearinghouseOld.Copy();
				List<Clearinghouse> listClinicsNew=listClinicsOld.ConvertAll(x => x.Copy());
				clearinghouseNew.Description=description;
				clearinghouseNew.ISA02=ClearinghouseCalls.GetPasswordEntered(isa02.typed,clearinghouseOld.ISA02,null,isClinic:false,isa02.isCleared);
				clearinghouseNew.LocationID=ClearinghouseCalls.GetPasswordEntered(location.typed,clearinghouseOld.LocationID,null,isClinic:false,location.isCleared);
				listClinicsNew[0].LocationID=ClearinghouseCalls.GetPasswordEntered(locationClinic.typed,listClinicsOld[0].LocationID,clearinghouseNew.LocationID,isClinic:true,locationClinic.isCleared);
				ClearinghouseCalls.Save(clearinghouseNew,clearinghouseOld,listClinicsNew,listClinicsOld,isNew:false);
			}
			Save("Example Clearinghouse",("",false),("",false),("",false));
			Assert.AreEqual(0,listBodies.Count,"Nothing changed, nothing sent.");
			Save("Another name",("",false),("",false),("",false));
			Assert.IsTrue(new[] { "ISA02","ISA04","LocationID" }.All(x => !listBodies[0].ToJsonString().Contains(x)));
			Save("Example Clearinghouse",("SAMPLE",false),("",true),("Sample-2",false));
			Assert.AreEqual(("SAMPLE","","Sample-2"),((string?)listBodies[1]["ISA02"],(string?)listBodies[1]["LocationID"],(string?)listBodies[1]["Clinics"]![0]!["LocationID"]));
			Assert.IsFalse(listBodies[1].ContainsKey("ISA04") || listBodies[1]["Clinics"]![1]!.AsObject().ContainsKey("LocationID"));
			Assert.IsTrue(listBodies.All(x => !x.ToJsonString().Contains("u0001")),"The mark is never sent.");
			//Neither the text nor whether there is one: that is no empty value
			stored.Remove("HasISA04");
			Assert.Throws<ApiException>(() => ClearinghouseCalls.GetEdit(14));
		}

		///<summary>Another connection was chosen, and what is stored for the one before is not used for it.</summary>
		[TestMethod]
		public void EditClearinghouse_WhatHasToBeEnteredAgain_IsSaidByItsName() {
			ServeStoredClearinghouse();
			_kit.Lists.Serve(ApiOperations.SaveClearinghouse,call => throw new FakeSetupListsApi.Refusal(409,"secret_needed_again","Enter them again.",x => x["errors"]=new JsonArray(
				new[] { "Password","ISA02","LocationID.1","Password.1","Password.2" }.Select(y => (JsonNode?)new JsonObject { ["field"]=y,["code"]="needed_again",["message"]="needed again" }).ToArray())),call => "/clearinghouses/14/Edit");
			(Clearinghouse clearinghouseOld,List<Clearinghouse> listClinicsOld)=ClearinghouseCalls.GetEdit(14);
			Clearinghouse clearinghouse=clearinghouseOld.Copy();
			clearinghouse.CommBridge=EclaimsCommBridge.EDS;
			ApiException ex=Assert.Throws<ApiException>(() => ClearinghouseCalls.Save(clearinghouse,clearinghouseOld,listClinicsOld.ConvertAll(x => x.Copy()),listClinicsOld,isNew:false));
			string text=ClearinghouseCalls.GetTextNeededAgain(ex,"Location ID",x => x==1,x => "North");
			StringAssert.EndsWith(text,"\r\n- Password\r\n- ISA02\r\n- Location ID, North\r\n- Password, North\r\n- Password, a clinic that you can't open\r\n\r\nSomebody who works in all clinics has to make this change.");
			Assert.IsFalse(ClearinghouseCalls.GetTextNeededAgain(ex,"Location ID",x => true,x => "North").Contains("Somebody"));
			Assert.AreEqual("",ClearinghouseCalls.GetTextNeededAgain(new ApiException("saveClearinghouse",409,"in_use","",""),"Location ID",x => true,x => "North"));
			Assert.AreEqual("",ClearinghouseCalls.GetTextNeededAgain(new ApiException("saveClearinghouse",409,ClearinghouseCalls.CodeNeededAgain,"",""),"Location ID",x => true,x => "North"),"No list without a line.");
			//The window shows it once and stays open
			List<string> listMessages=WindowRig.Run(() => {
				using OpenPmsDental.FormClearinghouseEdit formClearinghouseEdit=new OpenPmsDental.FormClearinghouseEdit { ClearinghouseHq=clearinghouse,ClearinghouseHqOld=clearinghouseOld,
					ListClearinghousesClin=listClinicsOld.ConvertAll(x => x.Copy()),ListClearinghousesClinOld=listClinicsOld,ListClinics=new List<Clinic>() };
				Assert.IsFalse((bool)typeof(OpenPmsDental.FormClearinghouseEdit).GetMethod("SaveRouted",System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.NonPublic)!
					.Invoke(formClearinghouseEdit,null)!);
			});
			string message=listMessages.Single();
			Assert.IsTrue(new[] { "- Password","- ISA02","- Location ID, a clinic that you can't open" }.All(x => message.Contains(x)),message);
			Assert.IsFalse(message.Contains("Enter them again."),"The window's words, not the server's beside them.");
		}

		///<summary>The list of clearinghouses: every page, only the clinics' rows; a refusal is not "no clinic has its own".</summary>
		[TestMethod]
		public void Clearinghouses_TheClinicsRowsAreRead_InPages() {
			List<JsonObject> listRows=Enumerable.Range(1,1001).Select(x => new JsonObject { ["ClearinghouseNum"]=x,["HqClearinghouseNum"]=1,["ClinicNum"]=x-1,["ExportPath"]=x==3 ? null : "C:\\Example\\"+x }).ToList();
			_kit.Lists.Serve(ApiOperations.ListClearinghouses,call => new JsonObject { ["Items"]=new JsonArray(listRows.Skip(int.Parse(call.Query["Offset"])).Take(int.Parse(call.Query["Limit"]))
				.Select(x => x.DeepClone()).ToArray()) });
			ReadThroughTheApi(() => {
				List<Clearinghouse> listClearinghouses=Clearinghouses.GetAllNonHq();
				_kit.AssertRequests("GET /clearinghouses?Limit=1000&Offset=0","GET /clearinghouses?Limit=1000&Offset=1000");
				Assert.AreEqual((1000,1L,1L,"C:\\Example\\2",""),(listClearinghouses.Count,listClearinghouses[0].ClinicNum,listClearinghouses[0].HqClearinghouseNum,listClearinghouses[0].ExportPath,listClearinghouses[1].ExportPath));
				_kit.Lists.RefusalNextRead=InsuranceKit.Refused(403,"forbidden","");
				Assert.Throws<ApiException>(() => Clearinghouses.GetAllNonHq());
			});
		}

		///<summary>What a clinic has of its own lies over the practice's row. What the answer is without is not known in the result, whatever the practice's row has there, and can be asked for without an
		///exception; what is always the practice's stays.</summary>
		[TestMethod]
		public void ClearinghouseOfAClinic_LiesOverThePractices_AndSaysWhatIsNotKnown() {
			JsonObject MakeRow(long clearinghouseNum,string responsePath) {
				return new JsonObject { ["ClearinghouseNum"]=clearinghouseNum,["Description"]="Sample",["ExportPath"]="",["Payors"]="",["Eformat"]="x837D_5010_dental",["ISA05"]="ZZ",["ISA07"]="ZZ",["ISA08"]="CLINIC",
					["ISA15"]="P",["ResponsePath"]=responsePath,["SenderName"]="Example Clinic",["SenderTelephone"]="",["GS03"]="CLINIC",["ISA16"]="",["SeparatorData"]="",["SeparatorSegment"]="",["ClinicNum"]=5,
					["HqClearinghouseNum"]=14,["IsEraDownloadAllowed"]="None",["IsClaimExportAllowed"]=false,["IsAttachmentSendAllowed"]=true,["LocationID"]="",["CommBridge"]="ClaimConnect" };
			}
			JsonArray jsonArray=new JsonArray(MakeRow(32,"C:\\Example\\Later"),MakeRow(31,"C:\\Example\\Reports"));
			_kit.Lists.Serve(ApiOperations.ListClearinghouses,call => new JsonObject { ["Items"]=jsonArray.DeepClone() });
			Clearinghouse clearinghouseHq=new Clearinghouse { ClearinghouseNum=14,HqClearinghouseNum=14,ISA08="PRACTICE",ISA02="A",GS03="PRACTICE",ExportPath="C:\\Example\\Out",ResponsePath="C:\\Example\\In",
				SenderTIN="000000000",Password="Sample",ClientProgram="",LoginID="practice",SenderName="Example Dental",SenderTelephone="5035550101",LocationID="L1",EnableXConnect=true };
			ReadThroughTheApi(() => {
				Clearinghouse clearinghouse=Clearinghouses.OverrideFields(clearinghouseHq,Clearinghouses.GetForClinic(clearinghouseHq,5));
				_kit.AssertRequests("GET /clearinghouses?HqClearinghouseNum=14&ClinicNum=5");
				Assert.AreEqual((31L,5L,"C:\\Example\\Reports","C:\\Example\\Out","Example Clinic","5035550101"),(clearinghouse.ClearinghouseNum,clearinghouse.ClinicNum,clearinghouse.ResponsePath,clearinghouse.ExportPath,
					clearinghouse.SenderName,clearinghouse.SenderTelephone));
				Assert.AreEqual(("PRACTICE","A","PRACTICE","L1"),(clearinghouse.ISA08,clearinghouse.ISA02,clearinghouse.GS03,clearinghouse.LocationID));
				string[] arrayColumns={ "SenderTIN","Password","ClientProgram","LoginID","EnableXConnect" };
				Assert.IsTrue(arrayColumns.All(x => !clearinghouse.IsKnown(x) && clearinghouseHq.IsKnown(x)));
				Assert.IsTrue(clearinghouse.IsKnown("ISA02") && clearinghouse.IsKnown("LocationID"));
				Assert.Throws<ColumnNotKnownException>(() => clearinghouse.LoginID);
				Assert.Throws<ColumnNotKnownException>(() => clearinghouse.EnableXConnect);
				Assert.AreEqual("practice",clearinghouseHq.LoginID,"the practice's own row stays");
				jsonArray.Clear();
				clearinghouse=Clearinghouses.OverrideFields(clearinghouseHq,Clearinghouses.GetForClinic(clearinghouseHq,5));
				Assert.AreEqual((14L,"practice"),(clearinghouse.ClearinghouseNum,clearinghouse.LoginID),"a clinic without a row of its own");
				_kit.TakeRequests();
				Assert.IsNull(Clearinghouses.GetForClinic(clearinghouseHq,0));
				_kit.AssertRequests();
			});
		}

		[TestMethod]
		public void Clearinghouse_IsDeletedWhole() {
			_kit.Lists.Documents["/clearinghouses/14/Edit"]=new JsonObject { ["ClearinghouseNum"]=14 };
			_kit.Lists.Serve(ApiOperations.DeleteClearinghouse,call => null,call => "/clearinghouses/14/Edit");
			Clearinghouses.Delete(new Clearinghouse { ClearinghouseNum=14 });
			_kit.AssertRequests("GET /clearinghouses/14/Edit","DELETE /clearinghouses/14");
		}
		#endregion Clearinghouses
	}
}
