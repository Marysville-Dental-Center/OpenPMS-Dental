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

		///<summary>Older rows of the communication log are left: those before this day. Year 1 when all are here.</summary>
		public DateTime DateCommLogNext { get; private set; }
		///<summary>Of the first two coverages, for the two insurance boxes. None without the part Insurance.</summary>
		public IReadOnlyList<PatPlanBenefitsLeft> BenefitsLeft { get; private set; }=new List<PatPlanBenefitsLeft>();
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
			BenefitsLeft=Check(accountModule.BenefitsLeft,"BenefitsLeft");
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
			LoadData.DiscountPlanSub=jsonObject["DiscountPlanSub"]==null ? null : Read<DiscountPlanSub>(jsonObject,"DiscountPlanSub");
			LoadData.DiscountPlan=jsonObject["DiscountPlan"]==null ? null : Read<DiscountPlan>(jsonObject,"DiscountPlan");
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

		///<summary>The older rows of the communication log, which are put before the others.</summary>
		private void AddOlderCommLog(AccountModule accountModule) {
			List<AccountCommRow> listCommRows=Check(accountModule.CommLog,"CommLog");
			DateTime dateNext=ApiMaintenance.FromDate(accountModule.CommLogNext);
			if(dateNext.Year>1880 && dateNext>=DateCommLogNext) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetAccountModule.OperationId,"CommLogNext");//it would be asked for without end
			}
			_listCommRows=listCommRows.Concat(_listCommRows).ToList();
			DateCommLogNext=dateNext;
			LoadData.DataSetMain.Tables.Remove("Commlog");
			LoadData.DataSetMain.Tables.Add(AccountModuleTables.MakeCommLog(_listCommRows,LoadData.Fam));
		}
	}
}
