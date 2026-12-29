// READS-RD6 (docs/port-notes/READS-RD6.md, section 14, piece 2): the parts of the Account's answer: the communication log and the service date view against what the program reads from the database, and
// that a part comes when it was asked for, and only then. On the scratch database; synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.AccountArea;
using OpenPmsDentalBusiness.Api.Rows;
using ApiAccountEntry=OpenPmsDentalBusiness.Api.AccountEntry;
using Claim=OpenPmsDentalBusiness.Claim;
using Crud=OpenPmsDentalBusiness.Crud;
using EmailMessage=OpenPmsDentalBusiness.EmailMessage;

namespace BACCTTests {
	[TestClass]
	public class AccountModulePartsTests {
		[TestInitialize]
		public void TestInitialize() {
			TestDbAssembly.ConnectOrSkip();
			SalesTaxData.EnsureCodes();
		}

		private static AccountModuleData Read(Patient patient,AccountModuleParts parts,Action<JsonObject>? action=null) {
			return new AccountModuleData(new AccountModuleQuestion(patient.PatNum) { Parts=parts },MakeAnswer(patient,action));
		}

		private static JsonObject MakeAnswer(Patient patient,Action<JsonObject>? action=null) {
			return AccountModuleCompareTests.ToAnswer(new Family(new List<Patient> { patient }),new PatientNote { PatNum=patient.PatNum },new ApiAccountEntry[0],new AccountModuleAging(),action);
		}

		private static JsonArray ToArray(params object[] arrayValues) {
			return new JsonArray(arrayValues.Select(AccountModuleCompareTests.ToNode).ToArray());
		}

		private static JsonObject ToRow<T>(T row) where T:TableBase {
			return ApiRowValues.ToJson(ApiRowTables.Get<T>(),row);
		}

		private static DateTimeOffset ToApi(DateTime dateTime) {
			return DateTimeOffset.Parse(PracticeClock.ToApiText(dateTime),CultureInfo.InvariantCulture);
		}

		[TestMethod]
		public void CommLog_EveryKindOfRow_AsFromTheDatabase() {
			PracticeClock.FuncGetPracticeTimeOverride=() => new ApiPracticeTime(TimeZoneInfo.Utc,true);
			try {
				Patient patient=SalesTaxData.CreatePatient("Commlog");
				DateTime day=DateTime.Today.AddDays(-20);
				List<Def> listDefs=Defs.GetDefsForCategory(DefCat.CommLogTypes,true);
				Commlog commlog1=new Commlog { PatNum=patient.PatNum,CommDateTime=day.AddHours(9.5),CommType=listDefs[0].DefNum,Note="Sample note\r\nsecond line",Mode_=CommItemMode.Phone,CommSource=CommItemSource.User };
				commlog1.CommlogNum=Crud.CommlogCrud.Insert(commlog1);
				Commlog commlog2=new Commlog { PatNum=patient.PatNum,CommDateTime=day.AddDays(1),CommType=0,Note="",Mode_=CommItemMode.None,CommSource=CommItemSource.ApptReminder };
				commlog2.CommlogNum=Crud.CommlogCrud.Insert(commlog2);
				EmailMessage AddEmail(int days,EmailSentOrReceived emailSentOrReceived,HideInFlags hideIn) {
					EmailMessage emailMessage=new EmailMessage { PatNum=patient.PatNum,MsgDateTime=day.AddDays(days).AddHours(14),SentOrReceived=emailSentOrReceived,Subject="Sample subject",HideIn=hideIn,ToAddress="",FromAddress="",
						BodyText="",RecipientAddress="",RawEmailIn="",CcAddress="",BccAddress="",HtmlText="" };
					emailMessage.EmailMessageNum=Crud.EmailMessageCrud.Insert(emailMessage);
					return emailMessage;
				}
				EmailMessage emailMessage1=AddEmail(2,EmailSentOrReceived.Neither,HideInFlags.None);
				EmailMessage emailMessage2=AddEmail(3,EmailSentOrReceived.Sent,HideInFlags.AccountCommLog|HideInFlags.EmailInbox);
				FormPat formPat=new FormPat { PatNum=patient.PatNum,FormDateTime=day.AddDays(4).AddHours(8) };
				formPat.FormPatNum=Crud.FormPatCrud.Insert(formPat);
				Sheet sheet=new Sheet { PatNum=patient.PatNum,DateTimeSheet=day.AddDays(5).AddHours(10),SheetType=SheetTypeEnum.Consent,Description="Sample consent",FontName="",InternalNote="" };
				sheet.SheetNum=Crud.SheetCrud.Insert(sheet);
				DataTable tableDatabase=AccountModules.GetCommLog(patient,new Family(new List<Patient> { patient }));
				AccountCommRow[] arrayRows=new[] {
					new AccountCommRow { Type="Commlog",Number=commlog1.CommlogNum,PatNum=patient.PatNum,DateTime=ToApi(commlog1.CommDateTime),Note=commlog1.Note,CommType=commlog1.CommType,CommSource="User",Mode="Phone" },
					new AccountCommRow { Type="Commlog",Number=commlog2.CommlogNum,PatNum=patient.PatNum,DateTime=ToApi(commlog2.CommDateTime),CommSource="ApptReminder" },//what has nothing to say is left out
					new AccountCommRow { Type="Email",Number=emailMessage1.EmailMessageNum,PatNum=patient.PatNum,DateTime=ToApi(emailMessage1.MsgDateTime),Note="Sample subject",IsUnsent=true },
					new AccountCommRow { Type="Email",Number=emailMessage2.EmailMessageNum,PatNum=patient.PatNum,DateTime=ToApi(emailMessage2.MsgDateTime),Note="Sample subject",
						HideIn=new List<string> { "EmailInbox","AccountCommLog" } },
					new AccountCommRow { Type="Questionnaire",Number=formPat.FormPatNum,PatNum=patient.PatNum,DateTime=ToApi(formPat.FormDateTime) },
					new AccountCommRow { Type="Sheet",Number=sheet.SheetNum,PatNum=patient.PatNum,DateTime=ToApi(sheet.DateTimeSheet),Note="Sample consent" },
				};
				AccountModuleData accountModuleData=Read(patient,AccountModuleParts.CommLog,x => x["CommLog"]=ToArray(arrayRows));
				AccountModuleCompareTests.AssertSame(tableDatabase,accountModuleData.LoadData.DataSetMain.Tables["Commlog"]!,isNullBlank:true);
				Assert.AreEqual(6,tableDatabase.Rows.Count);
				Assert.IsFalse(accountModuleData.IsOlderLeft);
				//The newest part first, then what is older
				AccountModuleQuestion question=new AccountModuleQuestion(patient.PatNum) { Parts=AccountModuleParts.CommLog };
				JsonObject MakePage(int first,int count,string? next) {
					return MakeAnswer(patient,x => {
						x["CommLog"]=ToArray(arrayRows.Skip(first).Take(count).ToArray());
						x["CommLogNext"]=next;
					});
				}
				AccountModuleData accountModuleDataPages=new AccountModuleData(question,MakePage(3,3,day.AddDays(3).ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)));
				Assert.IsTrue(accountModuleDataPages.IsOlderLeft);
				AccountModuleQuestion questionOlder=accountModuleDataPages.MakeQuestionForOlder();
				Assert.AreEqual(day.AddDays(3),questionOlder.CommLogBefore);
				Assert.AreEqual(1,questionOlder.EntriesBefore.Year,"No older entries are left.");
				accountModuleDataPages.AddOlder(questionOlder,MakePage(0,3,null));
				AccountModuleCompareTests.AssertSame(tableDatabase,accountModuleDataPages.LoadData.DataSetMain.Tables["Commlog"]!,isNullBlank:true);
				Assert.IsFalse(accountModuleDataPages.IsOlderLeft);
			}
			finally {
				PracticeClock.FuncGetPracticeTimeOverride=null;
			}
		}

		[TestMethod]
		public void CommLog_WithAWordThatThisProgramDoesNotKnow_IsRefused() {
			Patient patient=SalesTaxData.CreatePatient("Commlogword");
			foreach(AccountCommRow accountCommRow in new[] { new AccountCommRow { Type="Pigeon" },new AccountCommRow { Type="Commlog",Mode="Pigeon" },new AccountCommRow { Type="Email",HideIn=new List<string> { "Pigeon" } } }) {
				Assert.ThrowsExactly<ApiException>(() => Read(patient,AccountModuleParts.CommLog,x => x["CommLog"]=ToArray(accountCommRow)));
			}
		}

		[TestMethod]
		public void Insurance_IsThePatientsOwnRows() {
			Patient patient=SalesTaxData.CreatePatient("Insuranceparts");
			(InsPlan insPlan,InsSub insSub,PatPlan patPlan)=SalesTaxData.AddInsurance(patient);
			AccountModuleData accountModuleData=Read(patient,AccountModuleParts.Insurance,x => {
				x["Insurance"]=new JsonArray(new JsonObject { ["PatNum"]=patient.PatNum,["Items"]=new JsonArray(new JsonObject { ["PatPlan"]=ToRow(patPlan),["InsSub"]=ToRow(insSub),["InsPlan"]=ToRow(insPlan),
					["Carrier"]=ToRow(Carriers.GetCarrier(insPlan.CarrierNum)) }) });
				x["BenefitsLeft"]=ToArray(new PatPlanBenefitsLeft { PatPlanNum=patPlan.PatPlanNum,PendingInsEst=12.25m,InsUsed=30.5m });
				foreach(string name in new[] { "FamilyAnnualMax","FamilyDeductible","AnnualMax","Deductible","DeductibleRemaining","Remaining" }) {
					x["BenefitsLeft"]![0]![name]=null;
				}
				x["BenefitsLeft"]![0]!["AnnualMax"]=1000;
				x["DiscountPlanSub"]=ToRow(new DiscountPlanSub { DiscountSubNum=4,DiscountPlanNum=7,PatNum=patient.PatNum,SubNote="" });
				x["DiscountPlan"]=ToRow(new DiscountPlan { DiscountPlanNum=7,Description="Sample discount plan",PlanNote="" });
				x["DiscountPlanUsed"]=12.5;
			});
			AccountModules.LoadData loadData=accountModuleData.LoadData;
			Assert.AreEqual(patPlan.PatPlanNum,loadData.ListPatPlans.Single().PatPlanNum);
			Assert.AreEqual(insPlan.CarrierNum,InsPlans.GetPlan(InsSubs.GetSub(loadData.ListPatPlans[0].InsSubNum,loadData.ListInsSubs).PlanNum,loadData.ListInsPlans).CarrierNum);
			Assert.AreEqual(insSub.SubscriberID,loadData.ListInsSubs[0].SubscriberID);
			Assert.AreEqual(1000d,accountModuleData.ListCoverages.Single().AnnualMax);
			Assert.IsNull(accountModuleData.ListCoverages[0].Deductible);
			Assert.AreEqual(12.25,accountModuleData.ListCoverages[0].Pending);
			Assert.AreEqual(30.5,accountModuleData.ListCoverages[0].Used);
			Assert.AreEqual(4,loadData.DiscountPlanSub.DiscountSubNum);
			Assert.AreEqual("Sample discount plan",loadData.DiscountPlan.Description);
			Assert.AreEqual(12.5m,accountModuleData.DiscountPlanUsed);
			//None of any
			loadData=Read(patient,AccountModuleParts.Insurance,x => {
				x["Insurance"]=new JsonArray();
				x["BenefitsLeft"]=new JsonArray();
			}).LoadData;
			Assert.AreEqual(0,loadData.ListPatPlans.Count);
			Assert.IsNull(loadData.DiscountPlanSub);
			Assert.IsNull(loadData.DiscountPlan);
		}

		[TestMethod]
		public void UnearnedMoney_ShownAndHidden_IsWhatTheModuleSums() {
			Patient patient=SalesTaxData.CreatePatient("Unearned");
			long unearnedType=Defs.GetDefsForCategory(DefCat.PaySplitUnearnedType,true).First(x => x.ItemValue=="").DefNum;
			AccountModuleData accountModuleData=Read(patient,AccountModuleParts.HiddenSplits,x => {
				x["Unearned"]=ToArray(new AccountModuleUnearnedItem { PatNum=patient.PatNum,UnearnedType=unearnedType,SplitAmt=40 });
				JsonObject split=AccountModuleCompareTests.ToNode(new AccountModuleHiddenSplitsItem { SplitNum=91,PayNum=81,PatNum=patient.PatNum,DatePay=new DateOnly(2026,2,3),SplitAmt=15.5m,UnearnedType=99999,PayType=6 })!.AsObject();
				foreach(string name in new[] { "ProvNum","ClinicNum","ProcNum","CodeNum","PayPlanNum" }) {
					split[name]=null;
				}
				x["HiddenSplits"]=new JsonArray(split);
			});
			List<PaySplit> listPaySplits=accountModuleData.LoadData.ListUnearnedSplits;
			Assert.AreEqual(40,listPaySplits.FindAll(x => x.UnearnedType==unearnedType).Sum(x => x.SplitAmt));
			PaySplit paySplit=listPaySplits.Single(x => x.UnearnedType==99999);
			Assert.AreEqual("91 81 15.5 2026-02-03",paySplit.SplitNum+" "+paySplit.PayNum+" "+paySplit.SplitAmt.ToString(CultureInfo.InvariantCulture)+" "+paySplit.DatePay.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture));
			Assert.AreEqual(6,accountModuleData.HiddenSplits[91].PayType);
		}

		[TestMethod]
		public void Ortho_SuperFamily_Fields_AndPopups() {
			Patient patient=SalesTaxData.CreatePatient("Otherparts");
			AccountModuleData accountModuleData=Read(patient,AccountModuleParts.Ortho|AccountModuleParts.SuperFamily|AccountModuleParts.PatFields|AccountModuleParts.PopUps,x => {
				JsonObject ortho=AccountModuleCompareTests.ToNode(new AccountModuleOrtho { DateFirstProc=new DateOnly(2026,2,3),MonthsTotal=24,MonthsInTreatment=9,
					LastClaims=new List<AccountModuleOrthoLastClaimsItem> { new AccountModuleOrthoLastClaimsItem { PatPlanNum=5,DateLastClaim=new DateOnly(2026,3,4) } } })!.AsObject();
				ortho["OrthoCases"]=ToArray(new AccountModuleOrthoOrthoCasesItem { OrthoCaseNum=21,PatNum=patient.PatNum,Fee=5000,BandingDate=new DateOnly(2026,2,3),IsActive=true,
					Procedures=new List<AccountModuleOrthoOrthoCasesItemProceduresItem> {
						new AccountModuleOrthoOrthoCasesItemProceduresItem { ProcNum=31,ProcLinkType="Banding",ProcStatus="C",ProcDate=new DateOnly(2026,2,3),AptNum=41 },
						new AccountModuleOrthoOrthoCasesItemProceduresItem { ProcNum=32,ProcLinkType="Debond",ProcStatus="None",ProcDate=new DateOnly(2028,2,3) },//an old row without a status
					} });
				ortho["OrthoCases"]![0]!["Procedures"]![1]!["AptNum"]=null;
				x["Ortho"]=ortho;
				x["SuperFamilyMembers"]=ToArray(
					new AccountModuleSuperFamilyMembersItem { PatNum=11,Guarantor=11,LName="Sample",FName="Head",PatStatus="Patient",BalTotal=100,InsEst=30,
						PatFields=new List<AccountModuleSuperFamilyMembersItemPatFieldsItem> { new AccountModuleSuperFamilyMembersItemPatFieldsItem { FieldName="Sample field",FieldValue="Sample value" } } },
					new AccountModuleSuperFamilyMembersItem { PatNum=12,Guarantor=11,LName="Sample",FName="Merged",PatStatus="NonPatient",IsMerged=true });
				x["PatFields"]=new JsonArray(ToRow(new PatField { PatFieldNum=3,PatNum=patient.PatNum,FieldName="Sample field",FieldValue="1" }));
				x["PopUps"]=new JsonArray(ToRow(new Popup { PopupNum=8,PatNum=patient.PatNum,Description="Sample popup" }));
			});
			AccountModules.LoadData loadData=accountModuleData.LoadData;
			Assert.AreEqual(new DateTime(2026,2,3),loadData.FirstOrthoProcDate);
			Assert.AreEqual(new DateTime(2026,3,4),loadData.DictDateLastOrthoClaims[5]);
			Assert.AreEqual(9,accountModuleData.Ortho!.MonthsInTreatment);
			OrthoCase orthoCase=accountModuleData.GetOrthoCases(out List<OrthoProcLink> listOrthoProcLinks,out List<Procedure> listProcedures).Single();
			Assert.AreEqual("21 5000 2026-02-03 True",orthoCase.OrthoCaseNum+" "+orthoCase.Fee+" "+orthoCase.BandingDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)+" "+orthoCase.IsActive);
			Assert.AreEqual("21 31 Banding,21 32 Debond",string.Join(",",listOrthoProcLinks.Select(x => x.OrthoCaseNum+" "+x.ProcNum+" "+x.ProcLinkType)));
			Assert.AreEqual("31 41 2 2026-02-03,32 0 0 2028-02-03",string.Join(",",listProcedures.Select(x => x.ProcNum+" "+x.AptNum+" "+(int)x.ProcStatus+" "
				+x.ProcDate.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture))));
			Assert.AreEqual(2,loadData.SuperFamilyMembers.Count);
			Assert.AreEqual("Head 100 30",loadData.SuperFamilyGuarantors.Select(x => x.FName+" "+x.BalTotal+" "+x.InsEst).Single());
			Assert.AreEqual(PatientStatus.NonPatient,loadData.SuperFamilyMembers[1].PatStatus);
			Assert.IsTrue(PatientLinks.WasPatientMerged(12,loadData.ListMergeLinks));
			Assert.IsFalse(PatientLinks.WasPatientMerged(11,loadData.ListMergeLinks));
			Assert.AreEqual("11 Sample value",loadData.ListPatFieldsSuperFam.Select(x => x.PatNum+" "+x.FieldValue).Single());
			Assert.AreEqual("1",loadData.ArrPatFields.Single().FieldValue);
			Assert.AreEqual("Sample popup",accountModuleData.PopUps!.Single().Description);
		}

		[TestMethod]
		[DataRow(AccountModuleParts.CommLog)]
		[DataRow(AccountModuleParts.Insurance)]
		[DataRow(AccountModuleParts.HiddenSplits)]
		[DataRow(AccountModuleParts.Ortho)]
		[DataRow(AccountModuleParts.SuperFamily)]
		[DataRow(AccountModuleParts.PatFields)]
		[DataRow(AccountModuleParts.PopUps)]
		[DataRow(AccountModuleParts.ServiceDateView)]
		public void APart_ThatWasAskedForAndIsNotThere_IsRefused(AccountModuleParts part) {
			Patient patient=SalesTaxData.CreatePatient("Partmissing");
			Assert.ThrowsExactly<ApiException>(() => Read(patient,part));
		}

		///<summary>What the title bar and the grids say of a member without a further read.</summary>
		[TestMethod]
		public void Member_HasTheAgeAndTheSpecialtyOfTheAnswer() {
			Patient patient=SalesTaxData.CreatePatient("Agetold");
			patient.Birthdate=DateTime.MinValue;//as a user without the permission gets it
			Def def=new Def { Category=DefCat.ClinicSpecialty,ItemName="Synthetic specialty "+patient.PatNum };
			Crud.DefCrud.Insert(def);
			Defs.RefreshCache();
			Patient patientRead=Read(patient,AccountModuleParts.None,x => {
				x["MemberFacts"]![0]!["AgeYears"]=41;
				x["MemberFacts"]![0]!["Specialty"]=def.DefNum;
			}).LoadData.Fam.ListPats[0];
			Assert.AreEqual(41,patientRead.Age);
			Assert.AreEqual(def.ItemName,patientRead.Specialty);
			Assert.AreEqual("",Read(patient,AccountModuleParts.None).LoadData.Fam.ListPats[0].Specialty);
			Assert.ThrowsExactly<ApiException>(() => Read(patient,AccountModuleParts.None,x => x["MemberFacts"]=new JsonArray()));
		}

		[TestMethod]
		public void AnAnswerWithoutParts_HasNothingInTheirPlace() {
			AccountModuleData accountModuleData=Read(SalesTaxData.CreatePatient("Noparts"),AccountModuleParts.None);
			AccountModules.LoadData loadData=accountModuleData.LoadData;
			Assert.IsFalse(loadData.DataSetMain.Tables.Contains("Commlog"));
			Assert.IsNull(loadData.ListPatPlans);
			Assert.IsNull(loadData.ArrPatFields);
			Assert.IsNull(loadData.SuperFamilyMembers);
			Assert.IsNull(accountModuleData.Ortho);
			Assert.IsNull(accountModuleData.PopUps);
			Assert.AreEqual(0,loadData.ListUnearnedSplits.Count);
		}

		[TestMethod]
		[DataRow(false,false)]
		[DataRow(true,false)]
		[DataRow(true,true)]
		public void ServiceDateView_AsFromTheDatabase(bool isDetailed,bool isWithFirstDay) {
			Patient patient=SalesTaxData.CreatePatient("Servicedates");
			(InsPlan insPlan,InsSub insSub,PatPlan _)=SalesTaxData.AddInsurance(patient);
			long provNum=SalesTaxData.ProvNumDefault();
			DateTime day1=DateTime.Today.AddDays(-30);
			DateTime day2=DateTime.Today.AddDays(-10);
			long adjType=SalesTaxData.OtherAdjType();
			long payType=Defs.GetDefsForCategory(DefCat.PaymentTypes,true)[0].DefNum;
			Procedure procedure1=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,100,ProcStat.C,day1);
			DataCore.NonQ("UPDATE procedurelog SET ToothNum='3',Surf='MO' WHERE ProcNum="+procedure1.ProcNum);
			Payment payment=AccountModuleCompareTests.AddPayment(patient,payType,30,25,"","",new PaySplit { PatNum=patient.PatNum,SplitAmt=30,ProcNum=procedure1.ProcNum });
			Adjustment adjustment1=SalesTaxData.CreateAdjustment(patient,-15,day1,adjType);
			Procedure procedure2=SalesTaxData.CreateProc(patient,SalesTaxData.CODE_PLAIN,200,ProcStat.C,day2);
			Claim claim=AccountModuleCompareTests.AddClaim(insPlan,insSub,patient,"P","S",10,x => { x.ClaimFee=200;x.InsPayEst=90;x.WriteOff=10; });
			long claimProcNum=AccountModuleCompareTests.AddClaimProc(insPlan,insSub,patient,procedure2,claim,ClaimProcStatus.NotReceived,x => { x.FeeBilled=200;x.InsPayEst=90;x.WriteOff=10; }).ClaimProcNum;
			Adjustment adjustment2=SalesTaxData.CreateAdjustment(patient,5,day2,adjType,procedure2.ProcNum);
			string adjName=Defs.GetName(DefCat.AdjTypes,adjType);
			DateOnly date1=DateOnly.FromDateTime(day1);
			DateOnly date2=DateOnly.FromDateTime(day2);
			ServiceDateViewOptions options=new ServiceDateViewOptions { IsDetailed=isDetailed };
			List<AccountModuleServiceDateViewItemsItem> listItems=new List<AccountModuleServiceDateViewItemsItem>();
			if(isWithFirstDay) {
				options.DateFrom=day2;
				listItems.Add(new AccountModuleServiceDateViewItemsItem { RowType="BalanceForward",InsBal=0,AcctBal=55 });
			}
			else {
				listItems.Add(new AccountModuleServiceDateViewItemsItem { RowType="Procedure",Type="Procedure",PrimaryKey=procedure1.ProcNum,PatNum=patient.PatNum,ServiceDate=date1,TransDate=date1,ProcNum=procedure1.ProcNum,
					CodeNum=procedure1.CodeNum,ToothNum="3",Surf="MO",Charge=100,ProvNum=provNum,Description=SalesTaxData.CODE_PLAIN+":#3-MO-"+SalesTaxData.CODE_PLAIN,InsBal=0,AcctBal=70 });
				listItems.Add(new AccountModuleServiceDateViewItemsItem { RowType="Attached",Type="PaySplit",PrimaryKey=PIn.Long(DataCore.GetScalar("SELECT SplitNum FROM paysplit WHERE PayNum="+payment.PayNum)),PatNum=patient.PatNum,
					ServiceDate=date1,TransDate=DateOnly.FromDateTime(payment.PayDate),ProcNum=procedure1.ProcNum,ParentNum=payment.PayNum,Credit=30,ProvNum=provNum,
					Description="PatPay- "+Defs.GetName(DefCat.PaymentTypes,payType) });
				listItems.Add(new AccountModuleServiceDateViewItemsItem { RowType="Unattached",Type="Adjustment",PrimaryKey=adjustment1.AdjNum,PatNum=patient.PatNum,ServiceDate=date1,TransDate=date1,Credit=15,ProvNum=provNum,
					Description="Adj- "+adjName });
				listItems.Add(new AccountModuleServiceDateViewItemsItem { RowType="DayTotal",ServiceDate=date1,Charge=100,Credit=45,InsBal=0,AcctBal=55 });
			}
			listItems.Add(new AccountModuleServiceDateViewItemsItem { RowType="Procedure",Type="Procedure",PrimaryKey=procedure2.ProcNum,PatNum=patient.PatNum,ServiceDate=date2,TransDate=date2,ProcNum=procedure2.ProcNum,
				CodeNum=procedure2.CodeNum,Charge=200,ProvNum=provNum,Description=SalesTaxData.CODE_PLAIN+":"+SalesTaxData.CODE_PLAIN,InsBal=100,AcctBal=105 });
			listItems.Add(new AccountModuleServiceDateViewItemsItem { RowType="Attached",Type="Adjustment",PrimaryKey=adjustment2.AdjNum,PatNum=patient.PatNum,ServiceDate=date2,TransDate=date2,ProcNum=procedure2.ProcNum,Charge=5,
				ProvNum=provNum,Description="Adj- "+adjName });
			listItems.Add(new AccountModuleServiceDateViewItemsItem { RowType="Attached",Type="WriteOff",PrimaryKey=claimProcNum,PatNum=patient.PatNum,ServiceDate=date2,TransDate=date2,ProcNum=procedure2.ProcNum,ParentNum=claim.ClaimNum,
				ProvNum=provNum,Description="Ins Pay Est:90 WriteOff:10" });
			listItems.Add(new AccountModuleServiceDateViewItemsItem { RowType="DayTotal",ServiceDate=date2,Charge=205,Credit=0,InsBal=100,AcctBal=105 });
			listItems.Add(new AccountModuleServiceDateViewItemsItem { RowType="OverallTotal",Charge=isWithFirstDay ? 205 : 305,Credit=isWithFirstDay ? 0 : 45,InsBal=100,AcctBal=160 });
			List<ServiceDateViewRow> listRowsApi=Read(patient,AccountModuleParts.ServiceDateView,x => x["ServiceDateView"]=new JsonObject { ["Items"]=ToArray(listItems.ToArray()) }).GetServiceDateRows(isDetailed);
			string ToText(ServiceDateViewRow row) {
				return string.Join("|",typeof(ServiceDateViewRow).GetFields().Select(x => x.Name+"="+(x.GetValue(row) switch {
					decimal number => number.ToString("0.00",CultureInfo.InvariantCulture),
					DateTime dateTime => dateTime.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),
					object value => value.ToString(),
					_ => "",
				})));
			}
			Assert.AreEqual(string.Join("\r\n",RpServiceDateView.GetRows(patient.PatNum,isFamily:false,options).Select(ToText)),string.Join("\r\n",listRowsApi.Select(ToText)));
		}
	}
}
