// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 3.9): a patient field with the items of its pick list, as Edit Patient Field changes them: row by row in
// the database as before, or, once the setup lists are routed, kept in memory and saved whole through the OpenPMS API (savePatFieldDef), which gives a
// new name of the field or of an item to the patients' values too.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.PatientsArea;
using DbPatFieldDef=OpenPmsDentalBusiness.PatFieldDef;
using DbPatFieldPickItem=OpenPmsDentalBusiness.PatFieldPickItem;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>One patient field being edited. Routed (IsInMemory), nothing is stored before Save but a merge of two items.</summary>
	public sealed class PatFieldDefEdit {
		public static ApiWhole Whole { get; }=new ApiWhole(ApiOperations.GetPatFieldDefWhole,ApiOperations.SavePatFieldDef,ApiOperations.DeletePatFieldDef,
			nameof(PatFieldDefSave.PatFieldDefNum),"patient field",isInOrder:true);
		private readonly DbPatFieldDef _patFieldDef;
		private JsonObject? _jsonObjectOld;
		private List<DbPatFieldPickItem> _listPickItems=new List<DbPatFieldPickItem>();
		///<summary>The names the items have in the database, by key: the patients' values are found by them.</summary>
		private readonly Dictionary<long,string> _dictNamesStored=new Dictionary<long,string>();
		private long _keyNew;
		public bool IsInMemory { get; }
		///<summary>The super family grid's columns were renamed with the field (Save), or may have been: this computer reads its display fields again.</summary>
		public bool IsDisplayFieldRenamed { get; private set; }

		public PatFieldDefEdit(DbPatFieldDef patFieldDef) {
			_patFieldDef=patFieldDef;
			IsInMemory=SetupListsApi.IsOn();
			if(!IsInMemory || patFieldDef.PatFieldDefNum==0) {
				return;
			}
			_listPickItems=GetStoredItems();
			_listPickItems.ForEach(x => _dictNamesStored[x.PatFieldPickItemNum]=x.Name);
			_jsonObjectOld=MakeBody();
		}

		private List<DbPatFieldPickItem> GetStoredItems() {
			return PatFieldPickItems.GetWhere(x => x.PatFieldDefNum==_patFieldDef.PatFieldDefNum).OrderBy(x => x.ItemOrder).ToList();
		}

		///<summary>The pick list in its order.</summary>
		public List<DbPatFieldPickItem> GetItems() {
			return IsInMemory ? _listPickItems.ToList() : GetStoredItems();
		}

		///<summary>READS-SETUP: whether an item that patients have is refused by the save of the field, and the field by its delete, so that nobody asks before.</summary>
		public static bool IsUseAskedBySave() {
			return RecordUseReads.IsAskedByDelete(ApiArea.SetupLists);
		}

		///<summary>The patients whose value of the field is this item, by the name the database has.</summary>
		public List<long> GetPatNumsUsing(DbPatFieldPickItem patFieldPickItem) {
			if(!IsInMemory) {
				return PatFields.GetPatNumsUsingPickItem(patFieldPickItem.Name,PatFieldDefs.GetFieldName(patFieldPickItem.PatFieldDefNum));
			}
			return _dictNamesStored.TryGetValue(patFieldPickItem.PatFieldPickItemNum,out string? name)
				? PatFields.GetPatNumsUsingPickItem(name,PatFieldDefs.GetFieldName(_patFieldDef.PatFieldDefNum)) : new List<long>();
		}

		///<summary>Saves an item as its window leaves it, new when its key is 0. Not routed, a new name goes to the patients' values at once.</summary>
		public void SaveItem(DbPatFieldPickItem patFieldPickItem,string name,string abbreviation,bool isHidden) {
			if(!IsInMemory && patFieldPickItem.PatFieldPickItemNum!=0 && patFieldPickItem.Name!=name) {
				PatFields.UpdatePatFieldValues(PatFieldDefs.GetFieldName(patFieldPickItem.PatFieldDefNum),name,patFieldPickItem.Name);
			}
			patFieldPickItem.Name=name;
			patFieldPickItem.Abbreviation=abbreviation;
			patFieldPickItem.IsHidden=isHidden;
			bool isNew=patFieldPickItem.PatFieldPickItemNum==0;
			if(!IsInMemory) {
				if(isNew) {
					PatFieldPickItems.Insert(patFieldPickItem);
				}
				else {
					PatFieldPickItems.Update(patFieldPickItem);
				}
				return;
			}
			if(isNew) {
				patFieldPickItem.PatFieldPickItemNum=--_keyNew;
				_listPickItems.Add(patFieldPickItem);
			}
		}

		public void DeleteItem(DbPatFieldPickItem patFieldPickItem) {
			if(!IsInMemory) {
				PatFieldPickItems.Delete(patFieldPickItem.PatFieldPickItemNum);
				return;
			}
			_listPickItems.RemoveAll(x => x.PatFieldPickItemNum==patFieldPickItem.PatFieldPickItemNum);
		}

		///<summary>The items in another order.</summary>
		public void SetOrder(List<DbPatFieldPickItem> listPickItems) {
			if(IsInMemory) {
				_listPickItems=listPickItems.ToList();
				return;
			}
			bool hasChanged=false;
			for(int i=0;i<listPickItems.Count;i++) {
				if(listPickItems[i].ItemOrder==i) {
					continue;
				}
				listPickItems[i].ItemOrder=i;
				PatFieldPickItems.Update(listPickItems[i]);
				hasChanged=true;
			}
			if(hasChanged) {
				PatFieldPickItems.RefreshCache();
			}
		}

		///<summary>Why the two items cannot be merged now, or "". Routed, a merge works on the items as they are stored.</summary>
		public string GetMergeProblem(DbPatFieldPickItem patFieldPickItemA,DbPatFieldPickItem patFieldPickItemB) {
			if(!IsInMemory || new[] { patFieldPickItemA,patFieldPickItemB }.All(x => _dictNamesStored.TryGetValue(x.PatFieldPickItemNum,out string? name) && name==x.Name)) {
				return "";
			}
			return "Please save this field first: an item to merge is new or has a new name.";
		}

		///<summary>Merges item B into A, at once: A is renamed to both names and every patient's value of either becomes it.</summary>
		public void Merge(DbPatFieldPickItem patFieldPickItemA,DbPatFieldPickItem patFieldPickItemB) {
			string nameNew=patFieldPickItemA.Name+"/"+patFieldPickItemB.Name;
			if(!ApiRouting.IsRouted(ApiArea.SetupLists)) {
				string patFieldName=PatFieldDefs.GetFieldName(_patFieldDef.PatFieldDefNum);
				PatFields.UpdatePatFieldValues(patFieldName,nameNew,patFieldPickItemA.Name);
				PatFields.UpdatePatFieldValues(patFieldName,nameNew,patFieldPickItemB.Name);
				patFieldPickItemA.Name=nameNew;
				PatFieldPickItems.Update(patFieldPickItemA);
				PatFieldPickItems.Delete(patFieldPickItemB.PatFieldPickItemNum);
				return;
			}
			ApiSession apiSession=SetupListsApi.GetSession();
			ApiResponse<JsonObject> apiResponse=SetupListsApi.Read(apiSession,Whole,_patFieldDef.PatFieldDefNum);
			if(!SetupListsApi.Holds(_jsonObjectOld,apiResponse.Value,isInOrder:true)) {
				throw Rows.ApiRowAdapter<TableBase>.MakeChangedElsewhere(ApiOperations.MergePatFieldPickItems,Whole.What);
			}
			apiSession.Send<JsonObject>(new ApiCall(ApiOperations.MergePatFieldPickItems) {
				PathValues=SetupListsApi.PathOf(Whole,_patFieldDef.PatFieldDefNum),
				IfMatch=apiResponse.ETag,
				Body=new MergePatFieldPickItemsRequest { PatFieldPickItemNumInto=patFieldPickItemA.PatFieldPickItemNum,
					PatFieldPickItemNumFrom=patFieldPickItemB.PatFieldPickItemNum },
			});
			//What is stored now, so that the window's other changes can still be saved.
			patFieldPickItemA.Name=nameNew;
			_listPickItems.Remove(patFieldPickItemB);
			_dictNamesStored[patFieldPickItemA.PatFieldPickItemNum]=nameNew;
			_dictNamesStored.Remove(patFieldPickItemB.PatFieldPickItemNum);
			JsonArray jsonArray=_jsonObjectOld![nameof(PatFieldDefSave.PickItems)]!.AsArray();
			jsonArray.First(x => GetKey(x)==patFieldPickItemA.PatFieldPickItemNum)![nameof(PatFieldPickItemSave.Name)]=SetupListsApi.Text(nameNew);
			jsonArray.Remove(jsonArray.First(x => GetKey(x)==patFieldPickItemB.PatFieldPickItemNum));
		}

		private static long GetKey(JsonNode? jsonNode) {
			return SetupListsApi.GetLong(jsonNode?[nameof(PatFieldPickItemSave.PatFieldPickItemNum)]);
		}

		///<summary>Saves the field, whose name was fieldNameOld (null for a new field), and gives a new name to the patients' values and to the super
		///family grid's columns.</summary>
		public void Save(string? fieldNameOld) {
			bool isRenamed=fieldNameOld!=null && _patFieldDef.FieldName!=fieldNameOld;
			if(!ApiRouting.IsRouted(ApiArea.SetupLists)) {
				PatFieldDefs.Update(_patFieldDef);
				if(isRenamed) {
					PatFields.UpdateFieldName(_patFieldDef.FieldName,fieldNameOld);
					IsDisplayFieldRenamed=DisplayFields.RenamePatField(_patFieldDef.FieldName,fieldNameOld);
				}
			}
			else {
				_patFieldDef.PatFieldDefNum=SetupListsApi.SaveWhole(Whole,this,MakeBody(),_jsonObjectOld);
				IsDisplayFieldRenamed=isRenamed;//with the field, by the API, which does not say whether there were any: they are read again
			}
		}

		///<summary>The field's own place is left to the list (reorderPatFieldDefs), a new one goes last; the place of an item is its place in the list.
		///</summary>
		private JsonObject MakeBody() {
			return new JsonObject {
				[nameof(PatFieldDefSave.PatFieldDefNum)]=SetupListsApi.Key(_patFieldDef.PatFieldDefNum),
				[nameof(PatFieldDefSave.FieldName)]=SetupListsApi.Text(_patFieldDef.FieldName),
				[nameof(PatFieldDefSave.FieldType)]=SetupListsApi.Name(_patFieldDef.FieldType),
				[nameof(PatFieldDefSave.IsHidden)]=_patFieldDef.IsHidden,
				[nameof(PatFieldDefSave.PickItems)]=SetupListsApi.Rows(_listPickItems,x => new JsonObject {
					[nameof(PatFieldPickItemSave.PatFieldPickItemNum)]=SetupListsApi.Key(x.PatFieldPickItemNum),
					[nameof(PatFieldPickItemSave.Name)]=SetupListsApi.Text(x.Name),
					[nameof(PatFieldPickItemSave.Abbreviation)]=SetupListsApi.Text(x.Abbreviation),
					[nameof(PatFieldPickItemSave.IsHidden)]=x.IsHidden,
				}),
			};
		}
	}
}
