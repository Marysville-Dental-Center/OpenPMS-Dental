// MA-ROUTE-INS (docs/specs/api-insurance-setup.md, sections 3.9 to 3.13 and S19 to S26): discount plans, verification, the blue book's rules, claim forms, filing codes,
// coverage categories, payer IDs and clearinghouses once insurance setup is routed, against the fake API: the request, the rows afterwards, a refusal. A clearinghouse's
// password is synthetic, goes only when it was changed, and is in no log and no message. Fictional patients and carriers only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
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
			long count=InsuranceListCalls.SaveBlueBook(new object(),new BlueBookSettings { AllowedFeeSchedsAutomate=AllowedFeeSchedsAutomate.LegacyBlueBook,UcrFeePercent=80,IsGenerating=true },
				new[] { new InsBlueBookRule { InsBlueBookRuleNum=2,LimitValue=3,LimitType=InsBlueBookRuleLimitType.Years },new InsBlueBookRule { InsBlueBookRuleNum=1 } });
			Assert.AreEqual(6,count);
			JsonObject body=listBodies.Single();
			CollectionAssert.AreEqual(new[] { 2L,1L },body["Rules"]!.AsArray().Select(x => (long)x!["InsBlueBookRuleNum"]!).ToList());
			Assert.AreEqual(("LegacyBlueBook",80,true),((string?)body["AllowedFeeSchedsAutomate"],(int)body["InsBlueBookUcrFeePercent"]!,(bool)body["GenerateAllowedFeeScheds"]!));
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
			insFilingCodeSubtype.Descript="Other";
			InsFilingCodeSubtypes.Update(insFilingCodeSubtype);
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
