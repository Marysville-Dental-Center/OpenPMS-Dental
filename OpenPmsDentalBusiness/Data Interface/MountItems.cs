using System;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public class MountItems {
		///<summary>MA-ROUTE-IMAGES: a mount's slots are saved together through the OpenPMS API: the draft that is being edited, when that area is routed. Without one no slot is
		///written by itself, and it throws.</summary>
		private static bool GetDraft(string method,out Api.ImagesArea.MountLayoutDraft mountLayoutDraft) {
			mountLayoutDraft=Api.ImagesArea.ImagesCalls.IsOn() ? Api.ImagesArea.MountLayoutDraft.Current : null;
			if(mountLayoutDraft==null) {
				Api.ImagesArea.ImagesCalls.CheckDirect(method);
				return false;
			}
			return true;
		}

		public static long Insert(MountItem mountItem) {
			if(GetDraft("MountItems.Insert",out Api.ImagesArea.MountLayoutDraft mountLayoutDraft)) {
				return mountLayoutDraft.Insert(mountItem);
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				mountItem.MountItemNum=Meth.GetLong(MethodBase.GetCurrentMethod(),mountItem);
				return mountItem.MountItemNum;
			}
			return Crud.MountItemCrud.Insert(mountItem);
		}

		public static void Update(MountItem mountItem) {
			if(GetDraft("MountItems.Update",out Api.ImagesArea.MountLayoutDraft mountLayoutDraft)) {
				mountLayoutDraft.Update(mountItem);
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),mountItem);
				return;
			}
			Crud.MountItemCrud.Update(mountItem);
		}

		///<summary>Will throw an exception if any document(image) attached to this mountitem.</summary>
		public static void Delete(MountItem mountItem) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),mountItem);
				return;
			}
			string command="SELECT COUNT(*) FROM document WHERE MountItemNum="+POut.Long(mountItem.MountItemNum);
			string count=Db.GetCount(command);
			if(count!="0"){
				throw new ApplicationException(Lans.g("MountItems","Not allowed to delete a MountItem that has an attached image."));
			}
			if(GetDraft("MountItems.Delete",out Api.ImagesArea.MountLayoutDraft mountLayoutDraft)) {
				mountLayoutDraft.Delete(mountItem);
				return;
			}
			command="DELETE FROM mountitem WHERE MountItemNum='"+POut.Long(mountItem.MountItemNum)+"'";
			Db.NonQ(command);
			MountItemGuides.DeleteForMountItem(mountItem.MountItemNum);//the slot's camera guide
		}

		///<summary>Null when there is no such mount item.</summary>
		public static MountItem GetOne(long mountItemNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<MountItem>(MethodBase.GetCurrentMethod(),mountItemNum);
			}
			return Crud.MountItemCrud.SelectOne(mountItemNum);
		}

		///<summary>Returns the list of mount items associated with the given mount key. In order by ItemOrder, which is 1-indexed; those of one order (unmounted images, texts) by number.</summary>
		public static List<MountItem> GetItemsForMount(long mountNum) {
			if(Api.ImagesArea.MountLayoutDraft.Current?.MountNum==mountNum) {//MA-ROUTE-IMAGES: while its layout is edited
				return Api.ImagesArea.MountLayoutDraft.Current.GetItems();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List <MountItem>>(MethodBase.GetCurrentMethod(),mountNum);
			}
			if(Api.ImagesArea.ImageFiles.IsOn) {//READS-IMAGES: getMountView
				return Api.ImagesArea.ImageRecords.GetMountItems(mountNum,0).OrderBy(x => x.ItemOrder).ThenBy(x => x.MountItemNum).ToList();
			}
			string command="SELECT * FROM mountitem WHERE MountNum='"+POut.Long(mountNum)+"' ORDER BY ItemOrder,MountItemNum";
			return Crud.MountItemCrud.SelectMany(command);
		}

		/*
		///<summary>Returns the list of MountItems containing the passed list of MountItemNums. Ordered by MountItemNum.</summary>
		public static List<MountItem> GetMountItems(List<long> listMountItemNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<MountItem>>(MethodBase.GetCurrentMethod(),listMountItemNums);
			}
			string command="SELECT * FROM mountitem WHERE MountItemNum IN("+string.Join(",",listMountItemNums)+") ORDER BY MountItemNum";
			return Crud.MountItemCrud.SelectMany(command);
		}*/
	}
}