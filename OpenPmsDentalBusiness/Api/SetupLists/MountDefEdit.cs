// MA-ROUTE-2 (docs/specs/api-setup-lists-2.md, section 3.7): a mount layout with its slots and their guides, as Edit Mount changes them: row by row in the
// database as before, or, once the setup lists are routed, kept in memory and saved whole through the OpenPMS API (saveMountDef).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using DbMountDef=OpenPmsDentalBusiness.MountDef;
using DbMountItemDef=OpenPmsDentalBusiness.MountItemDef;
using DbMountItemDefGuide=OpenPmsDentalBusiness.MountItemDefGuide;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	///<summary>One mount layout being edited. Routed (IsInMemory), nothing is stored before Save. In memory the slots GetItems gives are the layout's own:
	///a change to one needs no more than UpdateItem, which then does nothing.</summary>
	public sealed class MountDefEdit {
		public static ApiWhole Whole { get; }=new ApiWhole(ApiOperations.GetMountDefWhole,ApiOperations.SaveMountDef,ApiOperations.DeleteMountDef,
			nameof(MountDefSave.MountDefNum),"mount layout",isInOrder:true);
		private readonly DbMountDef _mountDef;
		private readonly JsonObject? _jsonObjectOld;
		private readonly List<DbMountItemDef> _listMountItemDefs=new List<DbMountItemDef>();
		///<summary>The guide of each slot that has one, by the slot's key (below 0 for a new slot).</summary>
		private readonly Dictionary<long,DbMountItemDefGuide> _dictGuides=new Dictionary<long,DbMountItemDefGuide>();
		///<summary>Where each slot was when the layout was loaded.</summary>
		private readonly Dictionary<long,(int xpos,int ypos)> _dictPlacesOld=new Dictionary<long,(int xpos,int ypos)>();
		private long _keyNew;
		public bool IsInMemory { get; }

		public MountDefEdit(DbMountDef mountDef) {
			_mountDef=mountDef;
			IsInMemory=SetupListsApi.IsOn();
			if(IsInMemory && mountDef.MountDefNum!=0) {
				List<DbMountItemDefGuide> listMountItemDefGuides;
				(_listMountItemDefs,listMountItemDefGuides)=ReadSlots(mountDef.MountDefNum);
				_dictGuides=listMountItemDefGuides.ToDictionary(x => x.MountItemDefNum);
				_dictPlacesOld=GetPlaces();
				_jsonObjectOld=MakeBody(null);
			}
		}

		private static (List<DbMountItemDef> listMountItemDefs,List<DbMountItemDefGuide> listMountItemDefGuides) ReadSlots(long mountDefNum) {
			if(ApiRouting.IsReadRouted(ApiArea.SetupLists)) {//slots and guides are one answer
				return MountDefReads.Read(mountDefNum);
			}
			List<DbMountItemDef> listMountItemDefs=MountItemDefs.GetForMountDef(mountDefNum);
			return (listMountItemDefs,MountItemDefGuides.GetForMountItemDefs(listMountItemDefs.Select(x => x.MountItemDefNum).ToList()));
		}

		///<summary>A layout through the API with its slots and guides as they were loaded, or as the program made them for a new one, so without the
		///database.</summary>
		public MountDefEdit(DbMountDef mountDef,List<DbMountItemDef> listMountItemDefs,List<DbMountItemDefGuide> listMountItemDefGuides) {
			_mountDef=mountDef;
			IsInMemory=true;
			_listMountItemDefs=listMountItemDefs;
			_dictGuides=listMountItemDefGuides.ToDictionary(x => x.MountItemDefNum);
			_keyNew=Math.Min(0,listMountItemDefs.Select(x => x.MountItemDefNum).DefaultIfEmpty(0).Min());
			if(mountDef.MountDefNum!=0) {
				_dictPlacesOld=GetPlaces();
				_jsonObjectOld=MakeBody(null);
			}
		}

		private Dictionary<long,(int xpos,int ypos)> GetPlaces() {
			return _listMountItemDefs.ToDictionary(x => x.MountItemDefNum,x => (x.Xpos,x.Ypos));
		}

		#region Slots
		///<summary>The slots in their order; text items have order 0.</summary>
		public List<DbMountItemDef> GetItems() {
			return IsInMemory ? _listMountItemDefs.OrderBy(x => x.ItemOrder).ToList() : MountItemDefs.GetForMountDef(_mountDef.MountDefNum);
		}

		public void InsertItem(DbMountItemDef mountItemDef) {
			if(!IsInMemory) {
				MountItemDefs.Insert(mountItemDef);
				return;
			}
			mountItemDef.MountItemDefNum=--_keyNew;
			mountItemDef.TextShowing??="";//as the database gives it back: the window takes any other for a text item
			mountItemDef.ToothNumbers??="";
			mountItemDef.IsNew=false;//the layout has it: its window changes it from now on
			_listMountItemDefs.Add(mountItemDef);
		}

		public void UpdateItem(DbMountItemDef mountItemDef) {
			if(!IsInMemory) {
				MountItemDefs.Update(mountItemDef);
			}
		}

		public void DeleteItem(DbMountItemDef mountItemDef) {
			if(!IsInMemory) {
				MountItemDefs.Delete(mountItemDef.MountItemDefNum);
				return;
			}
			_listMountItemDefs.Remove(mountItemDef);
			_dictGuides.Remove(mountItemDef.MountItemDefNum);
		}

		public void DeleteAllItems() {
			if(!IsInMemory) {
				MountItemDefs.DeleteForMount(_mountDef.MountDefNum);
				return;
			}
			_listMountItemDefs.Clear();
			_dictGuides.Clear();
		}
		#endregion Slots

		#region Guides
		public DbMountItemDefGuide? GetGuide(long mountItemDefNum) {
			if(!IsInMemory) {
				return MountItemDefGuides.GetForMountItemDef(mountItemDefNum);
			}
			return _dictGuides.TryGetValue(mountItemDefNum,out DbMountItemDefGuide? mountItemDefGuide) ? mountItemDefGuide : null;
		}

		public void UpsertGuide(DbMountItemDefGuide mountItemDefGuide) {
			if(!IsInMemory) {
				MountItemDefGuides.Upsert(mountItemDefGuide);
				return;
			}
			_dictGuides[mountItemDefGuide.MountItemDefNum]=mountItemDefGuide;
		}

		public void DeleteGuide(long mountItemDefNum) {
			if(!IsInMemory) {
				MountItemDefGuides.DeleteForMountItemDef(mountItemDefNum);
				return;
			}
			_dictGuides.Remove(mountItemDefNum);
		}

		///<summary>MountItemDefGuides.IsPhotoMountDef.</summary>
		public bool IsPhotoMount() {
			return IsInMemory ? GetPictureSlots().Any(IsPhotoSlot) : MountItemDefGuides.IsPhotoMountDef(_mountDef.MountDefNum);
		}

		///<summary>MountItemDefGuides.IsMixedMountDef.</summary>
		public bool IsMixedMount() {
			return IsInMemory ? GetPictureSlots().Any(IsPhotoSlot) && !GetPictureSlots().All(IsPhotoSlot) : MountItemDefGuides.IsMixedMountDef(_mountDef.MountDefNum);
		}

		///<summary>MountItemDefGuides.SetMountType: every slot follows the type of the mount.</summary>
		public void SetMountType(bool isPhotoMount) {
			if(!IsInMemory) {
				MountItemDefGuides.SetMountType(_mountDef.MountDefNum,isPhotoMount);
				return;
			}
			foreach(DbMountItemDef mountItemDef in GetPictureSlots()) {
				DbMountItemDefGuide? mountItemDefGuide=MountItemDefGuides.GetForType(mountItemDef.MountItemDefNum,GetGuide(mountItemDef.MountItemDefNum),isPhotoMount);
				if(mountItemDefGuide==null) {
					_dictGuides.Remove(mountItemDef.MountItemDefNum);
				}
				else {
					_dictGuides[mountItemDef.MountItemDefNum]=mountItemDefGuide;
				}
			}
		}

		private List<DbMountItemDef> GetPictureSlots() {
			return _listMountItemDefs.FindAll(x => string.IsNullOrEmpty(x.TextShowing));
		}

		private bool IsPhotoSlot(DbMountItemDef mountItemDef) {
			return GetGuide(mountItemDef.MountItemDefNum)?.SlotKind is MountSlotKind mountSlotKind && mountSlotKind!=MountSlotKind.Radiograph;
		}
		#endregion Guides

		#region Saving
		///<summary>Saves the layout: the row and the type of its slots when they are stored already, else all of it. Through the API it throws ApiException, with nothing sent, for
		///a slot that was left above the layout, where the window adds it: its text names the slot.</summary>
		public void Save(bool isPhotoMount) {
			if(!ApiRouting.IsRouted(ApiArea.SetupLists)) {
				MountDefs.Update(_mountDef);
				MountItemDefGuides.SetMountType(_mountDef.MountDefNum,isPhotoMount);//FB-1: no mixed mount is left behind
				return;
			}
			DbMountItemDef? mountItemDefOutside=GetItems().Find(x => MountSlotPlaces.IsPutOutside(x.Xpos,x.Ypos,
				_dictPlacesOld.TryGetValue(x.MountItemDefNum,out (int,int) placeOld) ? placeOld : ((int,int)?)null));
			if(mountItemDefOutside!=null) {
				throw new ApiException(Whole.Save.OperationId,422,MountSlotPlaces.CodeOutside,"",
					MountSlotPlaces.GetTextOutside(mountItemDefOutside.ItemOrder,mountItemDefOutside.TextShowing));
			}
			SetMountType(isPhotoMount);
			_mountDef.MountDefNum=SetupListsApi.SaveWhole(Whole,this,MakeBody(isPhotoMount),_jsonObjectOld);
		}

		///<summary>Adds a layout the program made, whole.</summary>
		public static void SaveNew(DbMountDef mountDef,List<DbMountItemDef> listMountItemDefs,List<DbMountItemDefGuide> listMountItemDefGuides,bool isPhotoMount) {
			new MountDefEdit(mountDef,listMountItemDefs,listMountItemDefGuides).Save(isPhotoMount);
		}

		///<summary>One slot changed outside the layout's window (Always rotate this slot): the layout is read, the slot's columns put in it, and it is
		///saved with everything else as the API has it.</summary>
		internal static void SaveItem(DbMountItemDef mountItemDef) {
			ApiSession apiSession=SetupListsApi.GetSession();
			ApiResponse<JsonObject> apiResponse=SetupListsApi.Read(apiSession,Whole,mountItemDef.MountDefNum);
			JsonArray jsonArray=apiResponse.Value![nameof(MountDefWhole.Items)] as JsonArray??throw Rows.ApiRowValues.MakeInvalidAnswer(Whole.Get.OperationId,"Items");
			JsonArray jsonArrayItems=new JsonArray();
			bool isFound=false;
			foreach(JsonNode? jsonNode in jsonArray) {
				long key=SetupListsApi.GetLong(jsonNode?[nameof(MountItemDefSave.MountItemDefNum)]);
				if(key==mountItemDef.MountItemDefNum) {
					isFound=true;
					jsonArrayItems.Add((JsonNode)MakeItem(mountItemDef));
				}
				else {//A field left out keeps its value.
					jsonArrayItems.Add((JsonNode)new JsonObject { [nameof(MountItemDefSave.MountItemDefNum)]=key });
				}
			}
			if(!isFound) {
				throw new ApiPreconditionFailedException(Whole.Save.OperationId,"changed_elsewhere","",Whole.What);
			}
			apiSession.Send<JsonObject>(new ApiCall(Whole.Save) { IfMatch=apiResponse.ETag,
				Body=new JsonObject { [nameof(MountDefSave.MountDefNum)]=mountItemDef.MountDefNum,[nameof(MountDefSave.Items)]=jsonArrayItems } });
		}

		///<summary>isPhotoMount null: as the layout was loaded, which is compared with the API's. The order of the slots is their place in Items; a
		///layout's own ItemOrder is left to the list (reorderMountDefs).</summary>
		private JsonObject MakeBody(bool? isPhotoMount) {
			JsonObject jsonObject=new JsonObject {
				[nameof(MountDefSave.MountDefNum)]=SetupListsApi.Key(_mountDef.MountDefNum),
				[nameof(MountDefSave.Description)]=SetupListsApi.Text(_mountDef.Description),
				[nameof(MountDefSave.Width)]=_mountDef.Width,
				[nameof(MountDefSave.Height)]=_mountDef.Height,
				[nameof(MountDefSave.ColorBack)]=_mountDef.ColorBack.ToArgb(),
				[nameof(MountDefSave.ColorFore)]=_mountDef.ColorFore.ToArgb(),
				[nameof(MountDefSave.ColorTextBack)]=_mountDef.ColorTextBack.ToArgb(),
				[nameof(MountDefSave.ScaleValue)]=SetupListsApi.Text(_mountDef.ScaleValue),
				[nameof(MountDefSave.DefaultCat)]=SetupListsApi.Key(_mountDef.DefaultCat),
				[nameof(MountDefSave.FlipOnAcquire)]=_mountDef.FlipOnAcquire,
				[nameof(MountDefSave.AdjModeAfterSeries)]=_mountDef.AdjModeAfterSeries,
				[nameof(MountDefSave.Items)]=SetupListsApi.Rows(_listMountItemDefs.OrderBy(x => x.ItemOrder)
					.ThenBy(x => x.MountItemDefNum<0).ThenBy(x => Math.Abs(x.MountItemDefNum)),x => {
						JsonObject jsonObjectItem=MakeItem(x);
						DbMountItemDefGuide? mountItemDefGuide=GetGuide(x.MountItemDefNum);
						jsonObjectItem[nameof(MountItemDefSave.Guide)]=mountItemDefGuide==null ? null : new JsonObject {
							[nameof(MountItemDefSaveGuide.GuideLabel)]=SetupListsApi.Text(mountItemDefGuide.GuideLabel),
							[nameof(MountItemDefSaveGuide.IsMirror)]=mountItemDefGuide.IsMirror,
							[nameof(MountItemDefSaveGuide.SlotKind)]=SetupListsApi.Name(mountItemDefGuide.SlotKind),
						};
						return jsonObjectItem;
					}),
			};
			if(isPhotoMount!=null) {
				jsonObject[nameof(MountDefSave.IsPhotoMount)]=isPhotoMount.Value;
			}
			return jsonObject;
		}

		///<summary>A slot without its guide.</summary>
		private static JsonObject MakeItem(DbMountItemDef mountItemDef) {
			return new JsonObject {
				[nameof(MountItemDefSave.MountItemDefNum)]=SetupListsApi.Key(mountItemDef.MountItemDefNum),
				[nameof(MountItemDefSave.Xpos)]=mountItemDef.Xpos,
				[nameof(MountItemDefSave.Ypos)]=mountItemDef.Ypos,
				[nameof(MountItemDefSave.Width)]=mountItemDef.Width,
				[nameof(MountItemDefSave.Height)]=mountItemDef.Height,
				[nameof(MountItemDefSave.RotateOnAcquire)]=mountItemDef.RotateOnAcquire,
				[nameof(MountItemDefSave.ToothNumbers)]=SetupListsApi.Text(mountItemDef.ToothNumbers),
				[nameof(MountItemDefSave.TextShowing)]=SetupListsApi.Text(mountItemDef.TextShowing),
				[nameof(MountItemDefSave.FontSize)]=SetupListsApi.Number(mountItemDef.FontSize),
			};
		}
		#endregion Saving
	}
}
