// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 3.5): a procedure button with its codes, their visits and its auto codes, saved in one step by Edit
// Procedure Button: the rows in the database as before, or, once the setup lists are routed, saveProcButton.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using DbProcButton=OpenPmsDentalBusiness.ProcButton;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>One procedure button being edited. It keeps what the window loaded, so a change made elsewhere meanwhile is not overwritten.</summary>
	public sealed class ProcButtonEdit {
		public static ApiWhole Whole { get; }=new ApiWhole(ApiOperations.GetProcButtonWhole,ApiOperations.SaveProcButton,ApiOperations.DeleteProcButton,
			nameof(ProcButtonSave.ProcButtonNum),"procedure button",isInOrder:true);
		private readonly DbProcButton _procButton;
		private readonly DbProcButton _procButtonOld;
		private readonly JsonObject? _jsonObjectOld;

		///<summary>listCodeVisits and listAutoCodeNums: the button's, as loaded; both empty for a new button.</summary>
		public ProcButtonEdit(DbProcButton procButton,IEnumerable<ProcButtonCodeVisit> listCodeVisits,IEnumerable<long> listAutoCodeNums) {
			_procButton=procButton;
			_procButtonOld=procButton.Copy();
			if(procButton.ProcButtonNum!=0) {
				_jsonObjectOld=MakeBody(listCodeVisits,listAutoCodeNums);
			}
		}

		///<summary>Saves the button as it is now, with these codes and auto codes in their order. A new button goes after every other; one moved to
		///another category goes last in that one.</summary>
		public void Save(List<ProcButtonCodeVisit> listCodeVisits,List<long> listAutoCodeNums) {
			bool isNew=_procButton.ProcButtonNum==0;
			if(_procButton.Category!=_procButtonOld.Category) {
				//This will put it at the end of the order in the new category
				_procButton.ItemOrder=ListOrder.GetNext(ProcButtons.GetForCat(_procButton.Category).Select(x => x.ItemOrder));
			}
			if(isNew) {
				_procButton.ItemOrder=ListOrder.GetNext(ProcButtons.GetDeepCopy().Select(x => x.ItemOrder));
			}
			if(ApiRouting.IsRouted(ApiArea.SetupLists)) {
				JsonObject jsonObject=MakeBody(listCodeVisits,listAutoCodeNums);
				if(isNew || _procButton.Category!=_procButtonOld.Category) {
					jsonObject[nameof(ProcButtonSave.ItemOrder)]=_procButton.ItemOrder;
				}
				_procButton.ProcButtonNum=SetupListsApi.SaveWhole(Whole,this,jsonObject,_jsonObjectOld);
				return;
			}
			if(isNew) {
				ProcButtons.Insert(_procButton);
			}
			else {
				ProcButtons.Update(_procButton);
			}
			ProcButtonItems.DeleteAllForButton(_procButton.ProcButtonNum);
			List<ProcButtonItemVisit> listVisits=new List<ProcButtonItemVisit>();//FB-3e
			for(int i=0;i<listCodeVisits.Count;i++) {
				ProcButtonItem procButtonItem=new ProcButtonItem { ProcButtonNum=_procButton.ProcButtonNum,CodeNum=listCodeVisits[i].CodeNum,ItemOrder=i+1 };
				ProcButtonItems.Insert(procButtonItem);
				if(listCodeVisits[i].Visit>0) {
					listVisits.Add(new ProcButtonItemVisit { ProcButtonItemNum=procButtonItem.ProcButtonItemNum,Visit=listCodeVisits[i].Visit });
				}
			}
			ProcButtonItemVisits.InsertMany(listVisits);
			for(int i=0;i<listAutoCodeNums.Count;i++) {
				ProcButtonItems.Insert(new ProcButtonItem { ProcButtonNum=_procButton.ProcButtonNum,AutoCodeNum=listAutoCodeNums[i],ItemOrder=i+1 });
			}
		}

		private JsonObject MakeBody(IEnumerable<ProcButtonCodeVisit> listCodeVisits,IEnumerable<long> listAutoCodeNums) {
			return new JsonObject {
				[nameof(ProcButtonSave.ProcButtonNum)]=SetupListsApi.Key(_procButton.ProcButtonNum),
				[nameof(ProcButtonSave.Description)]=SetupListsApi.Text(_procButton.Description),
				[nameof(ProcButtonSave.Category)]=SetupListsApi.Key(_procButton.Category),
				[nameof(ProcButtonSave.ButtonImage)]=SetupListsApi.Text(_procButton.ButtonImage),
				[nameof(ProcButtonSave.IsMultiVisit)]=_procButton.IsMultiVisit,
				[nameof(ProcButtonSave.Codes)]=SetupListsApi.Rows(listCodeVisits,x => new JsonObject {
					[nameof(ProcButtonSaveCodesItem.CodeNum)]=x.CodeNum,
					[nameof(ProcButtonSaveCodesItem.Visit)]=x.Visit>0 ? (JsonNode?)x.Visit : null,
				}),
				[nameof(ProcButtonSave.AutoCodeNums)]=SetupListsApi.Rows(listAutoCodeNums,x => x),
			};
		}
	}
}
