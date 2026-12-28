// READS-RD6 (docs/specs/api-reads.md, section 15; docs/port-notes/READS-RD6.md, part 1): what an answer of getAccountModule has beside the account itself, each part only when it was asked for.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.AppointmentsArea;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.AccountArea {
	public sealed partial class AccountModuleData {
		private List<AccountModuleServiceDateViewItemsItem> _listServiceDateItems=new List<AccountModuleServiceDateViewItemsItem>();
		private List<AccountCommRow> _listCommRows=new List<AccountCommRow>();
		private List<AccountCommRow> _listCommRowsOlder=new List<AccountCommRow>();

		///<summary>Older rows of the communication log are left: those before this day. Year 1 when all are here.</summary>
		public DateTime DateCommLogNext { get; private set; }
		///<summary>Of the first two coverages, for the two insurance boxes. None without the part Insurance.</summary>
		public List<CoverageLeft> ListCoverages { get; private set; }=new List<CoverageLeft>();
		///<summary>What the patient's discount plan has given already in its year. Null without such a plan.</summary>
		public decimal? DiscountPlanUsed { get; private set; }
		///<summary>With the code and the payment type of each split, so that neither is read again. The splits themselves are in LoadData.ListUnearnedSplits.</summary>
		public IReadOnlyDictionary<long,AccountModuleHiddenSplitsItem> HiddenSplits { get; private set; }=new Dictionary<long,AccountModuleHiddenSplitsItem>();
		///<summary>Null without the part Ortho.</summary>
		public AccountModuleOrtho? Ortho { get; private set; }
		///<summary>Null without the part PopUps.</summary>
		public IReadOnlyList<Popup>? PopUps { get; private set; }

		///<summary>Sets what the module takes from LoadData, and nothing for a part that was not asked for: the module must not take what is missing for empty.</summary>
		private void LoadParts(AccountModule accountModule,JsonObject jsonObject) {
			string operationId=ApiOperations.GetAccountModule.OperationId;
			//The hidden splits follow. The answer has the others added up already, which is all that the module shows of them.
			LoadData.ListUnearnedSplits=Unearned.Select(x => new PaySplit { PatNum=x.PatNum,UnearnedType=x.UnearnedType,SplitAmt=(double)x.SplitAmt }).ToList();
			if(Question.Has(AccountModuleParts.CommLog)) {
				_listCommRows=Check(accountModule.CommLog,"CommLog");
				DateCommLogNext=ApiMaintenance.FromDate(accountModule.CommLogNext);
				LoadData.DataSetMain.Tables.Add(AccountModuleTables.MakeCommLog(_listCommRows,LoadData.Fam));
			}
			if(Question.Has(AccountModuleParts.Insurance)) {
				LoadInsurance(accountModule,jsonObject,operationId);
			}
			if(Question.Has(AccountModuleParts.HiddenSplits)) {
				HiddenSplits=Check(accountModule.HiddenSplits,"HiddenSplits").ToDictionary(x => x.SplitNum);
				LoadData.ListUnearnedSplits.AddRange(HiddenSplits.Values.Select(x => new PaySplit {
					SplitNum=x.SplitNum,PayNum=x.PayNum,PatNum=x.PatNum,DatePay=ApiMaintenance.FromDate(x.DatePay),SplitAmt=(double)x.SplitAmt,UnearnedType=x.UnearnedType,ProvNum=x.ProvNum??0,
					ClinicNum=x.ClinicNum??0,ProcNum=x.ProcNum??0,PayPlanNum=x.PayPlanNum??0,
				}));
			}
			if(Question.Has(AccountModuleParts.Ortho)) {
				Ortho=Check(accountModule.Ortho,"Ortho");
				LoadData.FirstOrthoProcDate=ApiMaintenance.FromDate(Ortho.DateFirstProc);
				LoadData.DictDateLastOrthoClaims=new SerializableDictionary<long,DateTime>();
				foreach(AccountModuleOrthoLastClaimsItem lastClaim in Ortho.LastClaims) {
					LoadData.DictDateLastOrthoClaims[lastClaim.PatPlanNum]=ApiMaintenance.FromDate(lastClaim.DateLastClaim);
				}
			}
			if(Question.Has(AccountModuleParts.SuperFamily)) {
				LoadSuperFamily(Check(accountModule.SuperFamilyMembers,"SuperFamilyMembers"));
			}
			if(Question.Has(AccountModuleParts.PatFields)) {
				Check(accountModule.PatFields,"PatFields");
				LoadData.ArrPatFields=AppointmentPeriodTables.ReadRows<PatField>(jsonObject["PatFields"],operationId).ToArray();
			}
			if(Question.Has(AccountModuleParts.ServiceDateView)) {
				_listServiceDateItems=Check(accountModule.ServiceDateView,"ServiceDateView").Items;
			}
			if(Question.Has(AccountModuleParts.PopUps)) {
				Check(accountModule.PopUps,"PopUps");
				PopUps=AppointmentPeriodTables.ReadRows<Popup>(jsonObject["PopUps"],operationId);
			}
		}

		///<summary>As RpServiceDateView.GetRows, of the patient or the family and the days that were asked for. None without the part ServiceDateView.</summary>
		public List<ServiceDateViewRow> GetServiceDateRows(bool isDetailed) {
			return AccountModuleTables.MakeServiceDateRows(_listServiceDateItems,_accountPatientNames,Question.IsFamily,isDetailed);
		}

		private void LoadInsurance(AccountModule accountModule,JsonObject jsonObject,string operationId) {
			Check(accountModule.Insurance,"Insurance");
			List<PatPlanBenefitsLeft> listBenefitsLeft=Check(accountModule.BenefitsLeft,"BenefitsLeft");
			DiscountPlanUsed=accountModule.DiscountPlanUsed;
			LoadData.ListPatPlans=new List<PatPlan>();
			LoadData.ListInsSubs=new List<InsSub>();
			LoadData.ListInsPlans=new List<InsPlan>();
			T Read<T>(JsonNode? jsonNode,string name) where T:TableBase {
				return (T)ApiRowValues.FromRead(ApiRowTables.Get<T>(),(jsonNode?[name] as JsonObject)??throw ApiRowValues.MakeInvalidAnswer(operationId,name),operationId);
			}
			foreach(JsonNode? jsonNode in jsonObject["Insurance"]!.AsArray().SelectMany(x => x!["Items"]!.AsArray())) {
				LoadData.ListPatPlans.Add(Read<PatPlan>(jsonNode,"PatPlan"));
				InsSub insSub=Read<InsSub>(jsonNode,"InsSub");
				InsPlan insPlan=Read<InsPlan>(jsonNode,"InsPlan");
				if(LoadData.ListInsSubs.All(x => x.InsSubNum!=insSub.InsSubNum)) {
					LoadData.ListInsSubs.Add(insSub);
				}
				if(LoadData.ListInsPlans.All(x => x.PlanNum!=insPlan.PlanNum)) {
					LoadData.ListInsPlans.Add(insPlan);
				}
			}
			ListCoverages=LoadData.ListPatPlans.Take(2)
				.Select(x => ToCoverage(listBenefitsLeft.Find(y => y.PatPlanNum==x.PatPlanNum)??throw ApiRowValues.MakeInvalidAnswer(operationId,"BenefitsLeft"))).ToList();
			LoadData.DiscountPlanSub=jsonObject["DiscountPlanSub"]==null ? null : Read<DiscountPlanSub>(jsonObject,"DiscountPlanSub");
			LoadData.DiscountPlan=jsonObject["DiscountPlan"]==null ? null : Read<DiscountPlan>(jsonObject,"DiscountPlan");
		}

		private static CoverageLeft ToCoverage(PatPlanBenefitsLeft benefitsLeft) {
			return new CoverageLeft { PatPlanNum=benefitsLeft.PatPlanNum,FamilyAnnualMax=(double?)benefitsLeft.FamilyAnnualMax,FamilyDeductible=(double?)benefitsLeft.FamilyDeductible,
				AnnualMax=(double?)benefitsLeft.AnnualMax,Deductible=(double?)benefitsLeft.Deductible,DeductibleRemaining=(double?)benefitsLeft.DeductibleRemaining,Remaining=(double?)benefitsLeft.Remaining,
				Pending=(double)benefitsLeft.PendingInsEst,Used=(double)benefitsLeft.InsUsed };
		}

		///<summary>Of the members only what the grid of the super family shows. The heads' amounts are those stored last, as in the program.</summary>
		private void LoadSuperFamily(List<AccountModuleSuperFamilyMembersItem> listMembers) {
			LoadData.SuperFamilyMembers=listMembers.Select(x => new Patient {
				PatNum=x.PatNum,Guarantor=x.Guarantor,LName=x.LName,FName=x.FName,MiddleI=x.MiddleI,Preferred=x.Preferred,HasSuperBilling=x.HasSuperBilling,BalTotal=(double)(x.BalTotal??0),InsEst=(double)(x.InsEst??0),
				PatStatus=Enum.TryParse(x.PatStatus,out PatientStatus patientStatus) ? patientStatus : throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,"PatStatus"),
			}).ToList();
			LoadData.SuperFamilyGuarantors=LoadData.SuperFamilyMembers.FindAll(x => x.PatNum==x.Guarantor);
			LoadData.ListPatFieldsSuperFam=listMembers.SelectMany(x => (x.PatFields??new List<AccountModuleSuperFamilyMembersItemPatFieldsItem>())
				.Select(y => new PatField { PatNum=x.PatNum,FieldName=y.FieldName,FieldValue=y.FieldValue })).ToList();
			LoadData.ListMergeLinks.AddRange(listMembers.Where(x => x.IsMerged && LoadData.ListMergeLinks.All(y => y.PatNumFrom!=x.PatNum)).Select(x => new PatientLink { PatNumFrom=x.PatNum,LinkType=PatientLinkType.Merge }));
		}

		///<summary>The orthodontic cases, with the banding and debond procedures of each. None without the part Ortho.</summary>
		public List<OrthoCase> GetOrthoCases(out List<OrthoProcLink> listOrthoProcLinks,out List<Procedure> listProcedures) {
			string operationId=ApiOperations.GetAccountModule.OperationId;
			listOrthoProcLinks=new List<OrthoProcLink>();
			listProcedures=new List<Procedure>();
			List<OrthoCase> listOrthoCases=new List<OrthoCase>();
			foreach(AccountModuleOrthoOrthoCasesItem item in Ortho?.OrthoCases??new List<AccountModuleOrthoOrthoCasesItem>()) {
				OrthoCase orthoCase=new OrthoCase {
					OrthoCaseNum=item.OrthoCaseNum??throw ApiRowValues.MakeInvalidAnswer(operationId,"OrthoCaseNum"),PatNum=item.PatNum??0,ProvNum=item.ProvNum??0,ClinicNum=item.ClinicNum??0,Fee=(double)(item.Fee??0),
					FeeInsPrimary=(double)(item.FeeInsPrimary??0),FeeInsSecondary=(double)(item.FeeInsSecondary??0),FeePat=(double)(item.FeePat??0),BandingDate=ApiMaintenance.FromDate(item.BandingDate),
					DebondDate=ApiMaintenance.FromDate(item.DebondDate),DebondDateExpected=ApiMaintenance.FromDate(item.DebondDateExpected),IsTransfer=item.IsTransfer??false,OrthoType=item.OrthoType??0,
					SecDateTEntry=PracticeClock.FromApi(item.SecDateTEntry),SecUserNumEntry=item.SecUserNumEntry??0,SecDateTEdit=PracticeClock.FromApi(item.SecDateTEdit),IsActive=item.IsActive??false,
				};
				listOrthoCases.Add(orthoCase);
				foreach(AccountModuleOrthoOrthoCasesItemProceduresItem itemProcedure in item.Procedures) {
					listOrthoProcLinks.Add(new OrthoProcLink { OrthoCaseNum=orthoCase.OrthoCaseNum,ProcNum=itemProcedure.ProcNum,
						ProcLinkType=Enum.TryParse(itemProcedure.ProcLinkType,out OrthoProcType orthoProcType) ? orthoProcType : throw ApiRowValues.MakeInvalidAnswer(operationId,"ProcLinkType") });
					ApiRowTable apiRowTable=ApiRowTables.Get<Procedure>();
					JsonObject jsonObject=ApiRowValues.ToJson(apiRowTable,new Procedure { ProcNum=itemProcedure.ProcNum,AptNum=itemProcedure.AptNum??0,ProcDate=ApiMaintenance.FromDate(itemProcedure.ProcDate) });
					jsonObject["ProcStatus"]=itemProcedure.ProcStatus;//an old row can have none, which the row adapter knows
					listProcedures.Add((Procedure)ApiRowValues.FromRead(apiRowTable,jsonObject,operationId));
				}
			}
			return listOrthoCases;
		}

		///<summary>Of the older rows of the communication log one page.</summary>
		private void TakeOlderCommLog(AccountModule accountModule) {
			List<AccountCommRow> listCommRows=Check(accountModule.CommLog,"CommLog");
			DateTime dateNext=ApiMaintenance.FromDate(accountModule.CommLogNext);
			if(dateNext.Year>1880 && dateNext>=DateCommLogNext) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,"CommLogNext");//it would be asked for without end
			}
			_listCommRowsOlder=listCommRows.Concat(_listCommRowsOlder).ToList();
			DateCommLogNext=dateNext;
		}

		///<summary>What came of them is put before the others.</summary>
		private void AddOlderCommLog() {
			if(_listCommRowsOlder.Count==0) {
				return;
			}
			_listCommRows=_listCommRowsOlder.Concat(_listCommRows).ToList();
			LoadData.DataSetMain.Tables.Remove("Commlog");
			LoadData.DataSetMain.Tables.Add(AccountModuleTables.MakeCommLog(_listCommRows,LoadData.Fam));
		}
	}
}
