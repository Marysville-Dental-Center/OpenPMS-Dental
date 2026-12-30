using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using OpenPmsDentalBusiness;

namespace OpenPmsDentalBusiness {
	///<summary></summary>
	public class MountItemDefs {
		public static List<MountItemDef> GetForMountDef(long mountDefNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List <MountItemDef>>(MethodBase.GetCurrentMethod(),mountDefNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {
				return Api.SetupLists.MountDefReads.Read(mountDefNum).listMountItemDefs;
			}
			string command="SELECT * FROM mountitemdef WHERE MountDefNum='"+POut.Long(mountDefNum)+"' ORDER BY ItemOrder";
			return Crud.MountItemDefCrud.SelectMany(command);
		}

		public static List<MountItemDef> GetAll(){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List <MountItemDef>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return Api.Rows.ApiRows.List<MountItemDef>().OrderBy(x => x.ItemOrder).ToList();
			}
			string command="SELECT * FROM mountitemdef ORDER BY ItemOrder";
			return Crud.MountItemDefCrud.SelectMany(command);
		}

		///<summary></summary>
		public static void Update(MountItemDef mountItemDef) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),mountItemDef);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {//Always rotate this slot; Edit Mount saves its slots with the layout (MountDefEdit).
				Api.SetupLists.MountDefEdit.SaveItem(mountItemDef);
				return;
			}
			Crud.MountItemDefCrud.Update(mountItemDef);
		}

		///<summary></summary>
		public static long Insert(MountItemDef mountItemDef) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				mountItemDef.MountItemDefNum=Meth.GetLong(MethodBase.GetCurrentMethod(),mountItemDef);
				return mountItemDef.MountItemDefNum;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("mountitemdef");
			return Crud.MountItemDefCrud.Insert(mountItemDef);
		}

		///<summary>No need to surround with try/catch, because all deletions are allowed.</summary>
		public static void Delete(long mountItemDefNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),mountItemDefNum);
				return;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("mountitemdef");
			string command="DELETE FROM mountitemdef WHERE MountItemDefNum="+POut.Long(mountItemDefNum);
			Db.NonQ(command);
			MountItemDefGuides.DeleteForMountItemDef(mountItemDefNum);//the slot's camera guide
		}

		///<summary></summary>
		public static void DeleteForMount(long mountDefNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),mountDefNum);
				return;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("mountitemdef");
			MountItemDefGuides.DeleteForMountDef(mountDefNum);//the slots' camera guides, before the slots they are found through
			string command="DELETE FROM mountitemdef WHERE MountDefNum="+POut.Long(mountDefNum);
			Db.NonQ(command);
		}	
	}

		



		
	

	

	


}










