// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 3.4): an auto code with its items and their conditions, as Edit Auto Code changes them: row by row in
// the database as before, or, once the setup lists are routed, kept in memory and saved whole through the OpenPMS API (saveAutoCode); and the checks
// that window makes.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using DbAutoCode=OpenPmsDentalBusiness.AutoCode;
using DbAutoCodeItem=OpenPmsDentalBusiness.AutoCodeItem;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>One auto code being edited. Routed (IsInMemory), nothing is stored before Save, and leaving the window discards everything.</summary>
	public sealed class AutoCodeEdit {
		public static ApiWhole Whole { get; }=new ApiWhole(ApiOperations.GetAutoCodeWhole,ApiOperations.SaveAutoCode,ApiOperations.DeleteAutoCode,
			nameof(AutoCodeSave.AutoCodeNum),"auto code");
		private readonly DbAutoCode _autoCode;
		private readonly JsonObject? _jsonObjectOld;
		private List<DbAutoCodeItem> _listAutoCodeItems=new List<DbAutoCodeItem>();
		private long _keyNew;
		public bool IsInMemory { get; }

		///<summary>autoCode: the row of the list, or a new one (inserted already when not routed).</summary>
		public AutoCodeEdit(DbAutoCode autoCode) {
			_autoCode=autoCode;
			IsInMemory=SetupListsApi.IsOn();
			if(!IsInMemory || autoCode.AutoCodeNum==0) {
				return;
			}
			AutoCodeItems.RefreshCache();
			AutoCodeConds.RefreshCache();
			_listAutoCodeItems=AutoCodeItems.GetListForCode(autoCode.AutoCodeNum);
			_listAutoCodeItems.ForEach(x => x.ListConditions=AutoCodeConds.GetListForItem(x.AutoCodeItemNum));
			_jsonObjectOld=MakeBody();
		}

		///<summary>An auto code through the API with its items (and their ListConditions) as they were loaded, so without the database.</summary>
		public AutoCodeEdit(DbAutoCode autoCode,List<DbAutoCodeItem> listAutoCodeItems) {
			_autoCode=autoCode;
			IsInMemory=true;
			_listAutoCodeItems=listAutoCodeItems;
			_jsonObjectOld=autoCode.AutoCodeNum==0 ? null : MakeBody();
		}

		///<summary>The items, each with its ListConditions.</summary>
		public List<DbAutoCodeItem> GetItems() {
			if(!IsInMemory) {
				AutoCodeItems.RefreshCache();
				AutoCodeConds.RefreshCache();
				_listAutoCodeItems=AutoCodeItems.GetListForCode(_autoCode.AutoCodeNum);
				_listAutoCodeItems.ForEach(x => x.ListConditions=AutoCodeConds.GetListForItem(x.AutoCodeItemNum));
			}
			return _listAutoCodeItems;
		}

		///<summary>An item as its window leaves it, new when its key is 0.</summary>
		public void SaveItem(DbAutoCodeItem autoCodeItem,IEnumerable<AutoCondition> enumerableConditions) {
			List<AutoCodeCond> listConditions=enumerableConditions.Select(x => new AutoCodeCond { Cond=x }).ToList();
			if(IsInMemory) {
				if(autoCodeItem.AutoCodeItemNum==0) {
					autoCodeItem.AutoCodeItemNum=--_keyNew;
					_listAutoCodeItems.Add(autoCodeItem);
				}
				autoCodeItem.ListConditions=listConditions;
				return;
			}
			if(autoCodeItem.AutoCodeItemNum==0) {
				AutoCodeItems.Insert(autoCodeItem);
			}
			else {
				AutoCodeItems.Update(autoCodeItem);
			}
			AutoCodeConds.DeleteForItemNum(autoCodeItem.AutoCodeItemNum);
			foreach(AutoCodeCond autoCodeCond in listConditions) {
				autoCodeCond.AutoCodeItemNum=autoCodeItem.AutoCodeItemNum;
				AutoCodeConds.Insert(autoCodeCond);
			}
		}

		public void DeleteItem(DbAutoCodeItem autoCodeItem) {
			if(IsInMemory) {
				_listAutoCodeItems.Remove(autoCodeItem);
				return;
			}
			AutoCodeConds.DeleteForItemNum(autoCodeItem.AutoCodeItemNum);
			AutoCodeItems.Delete(autoCodeItem);
		}

		///<summary>Whether another auto code that still exists has the code. An item left by an auto code that is gone does not count: it is taken away,
		///by the API as it saves.</summary>
		public bool IsCodeInOtherAutoCode(long codeNum) {
			if(!AutoCodeItems.GetContainsKey(codeNum) || AutoCodeItems.GetOne(codeNum).AutoCodeNum==_autoCode.AutoCodeNum) {
				return false;
			}
			if(AutoCodes.GetContainsKey(AutoCodeItems.GetOne(codeNum).AutoCodeNum)) {
				return true;
			}
			if(!IsInMemory) {
				AutoCodeItems.Delete(AutoCodeItems.GetOne(codeNum));
			}
			return false;
		}

		///<summary>Saves the auto code: the row alone when its items are stored already, else all of it.</summary>
		public void Save() {
			if(!ApiRouting.IsRouted(ApiArea.SetupLists)) {
				AutoCodes.Update(_autoCode);
				return;
			}
			_autoCode.AutoCodeNum=SetupListsApi.SaveWhole(Whole,this,MakeBody(),_jsonObjectOld);
		}

		private JsonObject MakeBody() {
			return new JsonObject {
				[nameof(AutoCodeSave.AutoCodeNum)]=SetupListsApi.Key(_autoCode.AutoCodeNum),
				[nameof(AutoCodeSave.Description)]=SetupListsApi.Text(_autoCode.Description),
				[nameof(AutoCodeSave.IsHidden)]=_autoCode.IsHidden,
				[nameof(AutoCodeSave.LessIntrusive)]=_autoCode.LessIntrusive,
				[nameof(AutoCodeSave.Items)]=SetupListsApi.Rows(_listAutoCodeItems,x => new JsonObject {
					[nameof(AutoCodeItemSave.AutoCodeItemNum)]=SetupListsApi.Key(x.AutoCodeItemNum),
					[nameof(AutoCodeItemSave.CodeNum)]=SetupListsApi.Key(x.CodeNum),
					[nameof(AutoCodeItemSave.Conditions)]=SetupListsApi.Rows(x.ListConditions,y => SetupListsApi.Name(y.Cond)),
				}),
			};
		}

		///<summary>Why the items (with their ListConditions) do not make an auto code, in the words Edit Auto Code shows, or "".</summary>
		public static string GetProblem(IReadOnlyList<DbAutoCodeItem> listAutoCodeItems) {
			if(listAutoCodeItems.Count==0) {
				return "";
			}
			//Must have same number of conditions for each AutoCodeItem.
			int countConditions=listAutoCodeItems[0].ListConditions.Count;
			if(listAutoCodeItems.Any(x => x.ListConditions.Count!=countConditions)) {
				return Lans.g("FormAutoCodeEdit","All AutoCode items must have the same number of conditions.");
			}
			if(countConditions==0) {//Rest of the checks assume at least one condition.
				return "";
			}
			for(int i=1;i<listAutoCodeItems.Count;i++) {
				for(int j=0;j<i;j++) {
					if(Enumerable.Range(0,countConditions).All(x => listAutoCodeItems[i].ListConditions[x].Cond==listAutoCodeItems[j].ListConditions[x].Cond)) {
						return Lans.g("FormAutoCodeEdit","Cannot have two AutoCode Items with duplicate conditions.");
					}
				}
			}
			HashSet<AutoCondition> hashSetConditions=new HashSet<AutoCondition>(listAutoCodeItems.SelectMany(x => x.ListConditions).Select(x => x.Cond));
			bool isAntPost=hashSetConditions.Contains(AutoCondition.Posterior);
			bool isAntPreMol=hashSetConditions.Contains(AutoCondition.Premolar) || hashSetConditions.Contains(AutoCondition.Molar);
			bool isNumSurf=hashSetConditions.Any(AutoCodeConds.IsSurf);
			bool isFirstEachAdd=hashSetConditions.Contains(AutoCondition.First) || hashSetConditions.Contains(AutoCondition.EachAdditional);
			bool isMaxMand=hashSetConditions.Contains(AutoCondition.Maxillary) || hashSetConditions.Contains(AutoCondition.Mandibular);
			bool isPriPerm=hashSetConditions.Contains(AutoCondition.Primary) || hashSetConditions.Contains(AutoCondition.Permanent);
			bool isPontRet=hashSetConditions.Contains(AutoCondition.Pontic) || hashSetConditions.Contains(AutoCondition.Retainer);
			if(isAntPost && isAntPreMol) {
				return Lans.g("FormAutoCodeEdit","Cannot have both Posterior and Premolar/Molar categories.");
			}
			if(hashSetConditions.Contains(AutoCondition.Anterior) && !isAntPost && !isAntPreMol) {
				return Lans.g("FormAutoCodeEdit","Anterior condition is present without any corresponding posterior or premolar/molar condition.");
			}
			int countCategories=new[] { isAntPost,isAntPreMol,isNumSurf,isFirstEachAdd,isMaxMand,isPriPerm,isPontRet }.Count(x => x);
			if(countCategories!=countConditions) {//Every row has to have the same number of conditions
				return Lans.g("FormAutoCodeEdit","When using ")+countConditions+Lans.g("FormAutoCodeEdit"," condition(s), you must use conditions from ")
					+countConditions+Lans.g("FormAutoCodeEdit"," logical categories. You are using conditions from ")+countCategories
					+Lans.g("FormAutoCodeEdit"," logical categories.");
			}
			//Make sure that the number of AutoCodeItems is right. For example, if isAntPost and isNumSurf are the only true one, there should be 10 items.
			int countRequired=isAntPost ? 2 : 1;
			if(isAntPreMol) {
				countRequired*=isPriPerm ? 5 : 3;//with isPriPerm it would be 2*3, but primary premolars don't exist, so 2*3-1=5
			}
			else if(isPriPerm) {
				countRequired*=2;
			}
			if(isNumSurf) {
				countRequired*=5;
			}
			countRequired*=(isFirstEachAdd ? 2 : 1)*(isMaxMand ? 2 : 1)*(isPontRet ? 2 : 1);
			if(listAutoCodeItems.Count!=countRequired) {
				return Lans.g("FormAutoCodeEdit","For the condition categories you are using, you should have ")+countRequired
					+Lans.g("FormAutoCodeEdit"," entries in your list. You have ")+listAutoCodeItems.Count+".";
			}
			return "";
		}
	}
}
