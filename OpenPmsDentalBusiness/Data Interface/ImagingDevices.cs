using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Reflection;
using CodeBase;

namespace OpenPmsDentalBusiness{
	public class ImagingDevices{ 
		#region CachePattern
		private class ImagingDeviceCache : CacheListAbs<ImagingDevice> {
			protected override List<ImagingDevice> GetCacheFromDb() {
				string command="SELECT * FROM imagingdevice ORDER BY ItemOrder";
				return Crud.ImagingDeviceCrud.SelectMany(command);
			}
			protected override List<ImagingDevice> TableToList(DataTable table) {
				return Crud.ImagingDeviceCrud.TableToList(table);
			}
			protected override ImagingDevice Copy(ImagingDevice imagingDevice) {
				return imagingDevice.Copy();
			}
			protected override DataTable ListToTable(List<ImagingDevice> listImagingDevices) {
				return Crud.ImagingDeviceCrud.ListToTable(listImagingDevices,"ImagingDevice");
			}
			protected override void FillCacheIfNeeded() {
				ImagingDevices.GetTableFromCache(false);
			}
			protected override bool IsInListShort(ImagingDevice imagingDevice) {
				return true;
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static ImagingDeviceCache _imagingDeviceCache=new ImagingDeviceCache();

		public static List<ImagingDevice> GetDeepCopy(bool isShort=false) {
			return _imagingDeviceCache.GetDeepCopy(isShort);
		}

		public static bool GetExists(Predicate<ImagingDevice> match,bool isShort=false) {
			return _imagingDeviceCache.GetExists(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_imagingDeviceCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_imagingDeviceCache.FillCacheFromTable(table);
				return table;
			}
			return _imagingDeviceCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_imagingDeviceCache.ClearCache();
		}
		#endregion

		///<summary></summary>
		public static void Update(ImagingDevice imagingDevice,ImagingDevice imagingDeviceOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),imagingDevice,imagingDeviceOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Update(imagingDevice,imagingDeviceOld);
				return;
			}
			Crud.ImagingDeviceCrud.Update(imagingDevice);
		}

		///<summary></summary>
		public static long Insert(ImagingDevice imagingDevice) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				imagingDevice.ImagingDeviceNum=Meth.GetLong(MethodBase.GetCurrentMethod(),imagingDevice);
				return imagingDevice.ImagingDeviceNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.Rows.ApiRows.Insert(imagingDevice);
			}
			return Crud.ImagingDeviceCrud.Insert(imagingDevice);
		}

		///<summary>Moves the device at index up or down by one in the whole list, given in its order.</summary>
		public static void Move(List<ImagingDevice> listImagingDevices,int index,bool isUp) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.SetupListsApi.Reorder(Api.ApiOperations.ReorderImagingDevices,nameof(ImagingDevice.ImagingDeviceNum),nameof(ImagingDevice.ItemOrder),
					Api.SetupLists.SetupListsApi.Moved(listImagingDevices,index,isUp),x => x.ImagingDeviceNum,x => x.ItemOrder,(x,place) => x.ItemOrder=place);
				return;
			}
			int step=isUp ? -1 : 1;
			ImagingDevice imagingDevice=listImagingDevices[index];
			imagingDevice.ItemOrder+=step;
			Update(imagingDevice,imagingDevice);
			ImagingDevice imagingDeviceOther=listImagingDevices[index+step];
			imagingDeviceOther.ItemOrder-=step;
			Update(imagingDeviceOther,imagingDeviceOther);
		}

		///<summary>No need to surround with try/catch, because all deletions are allowed.</summary>
		public static void Delete(long imagingDeviceNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),imagingDeviceNum);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.Rows.ApiRows.Delete(new ImagingDevice { ImagingDeviceNum=imagingDeviceNum });
				return;
			}
			string command="DELETE FROM imagingdevice WHERE ImagingDeviceNum="+POut.Long(imagingDeviceNum);
			Db.NonQ(command);
			//DEVSET: the device's shared capture settings go with it.
			ImagingDeviceSettings.DeleteForDevice(imagingDeviceNum);
		}

		



	}
}
