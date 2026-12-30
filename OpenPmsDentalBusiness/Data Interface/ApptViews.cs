using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary>Handles database commands related to the apptview table in the database.</summary>
	public partial class ApptViews {
		public const long APPTVIEWNUM_NONE=0;
		#region Get Methods
		///<summary>Optionally pass in a clinic to filter the list of appointment views returned.</summary>
		public static List<ApptView> GetForClinic(long clinicNum=0,bool isShort=true) {
			Meth.NoCheckMiddleTierRole();
			if(clinicNum > 0) {
				return GetWhere(x => x.ClinicNum==clinicNum,isShort);
			}
			else {
				return GetDeepCopy(isShort);
			}
		}

		///<summary>GetForClinic for a window in which the user picks a view: for a user who is limited to clinics without the views of other clinics.</summary>
		public static List<ApptView> GetForUserod(long clinicNum,Userod userod) {
			Meth.NoCheckMiddleTierRole();
			List<long> listClinicNums=Clinics.GetClinicNumsOfAll(userod);
			return GetForClinic(clinicNum).FindAll(x => listClinicNums.Count==0 || listClinicNums.Contains(x.ClinicNum));
		}

		///<summary>Gets an ApptView from the cache.  If apptviewnum is not valid, then it returns null.</summary>
		public static ApptView GetApptView(long apptViewNum) {
			Meth.NoCheckMiddleTierRole();
			return GetFirstOrDefault(x => x.ApptViewNum==apptViewNum);
		}
		#endregion

		#region Insert
		///<summary></summary>
		public static long Insert(ApptView apptView) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				apptView.ApptViewNum=Meth.GetLong(MethodBase.GetCurrentMethod(),apptView);
				return apptView.ApptViewNum;
			}
			Api.AppointmentsArea.AppointmentCalls.CheckDirect("ApptViews.Insert");
			return Crud.ApptViewCrud.Insert(apptView);
		}
		#endregion

		#region Update
		///<summary>Up or Down in the setup list of a clinic's views: the row at index trades places with its neighbour, and the whole list gets the places it is shown in. Written to the
		///practice database; through the OpenPMS API the window sends the order.</summary>
		public static void Move(List<ApptView> listApptViews,int index,bool isUp) {
			Meth.NoCheckMiddleTierRole();
			ListOrder.Number(ListOrder.GetMoved(listApptViews,index,isUp),x => x.ItemOrder,(apptView,place) => {
				apptView.ItemOrder=place;
				Update(apptView);
			});
		}

		///<summary></summary>
		public static void Update(ApptView apptView){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),apptView);
				return;
			}
			Api.AppointmentsArea.AppointmentCalls.CheckDirect("ApptViews.Update");
			Crud.ApptViewCrud.Update(apptView);
		}
		#endregion

		#region Delete
		///<summary></summary>
		public static void Delete(ApptView apptView){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),apptView);
				return;
			}
			if(Api.AppointmentsArea.AppointmentCalls.IsRouted()) {//with its rows
				Api.AppointmentsArea.AppointmentSetupSaves.DeleteView(apptView.ApptViewNum);
				return;
			}
			string command="DELETE FROM apptview WHERE ApptViewNum = '"
				+POut.Long(apptView.ApptViewNum)+"'";
			Db.NonQ(command);
		}
		#endregion

		#region Misc Methods
		///<summary>Determines if the ApptView is the "None" view.  Null is considered to be the "None" view for compatibility with other methods that
		///expect the "None" view to be a null ApptView.</summary>
		public static bool IsNoneView(ApptView apptView) {
			Meth.NoCheckMiddleTierRole();
			return apptView==null || apptView.ApptViewNum==APPTVIEWNUM_NONE;
		}
		#endregion

		#region Cache Pattern
		private class ApptViewCache : CacheListAbs<ApptView> {
			protected override List<ApptView> GetCacheFromDb() {
				string command="SELECT * FROM apptview ORDER BY ClinicNum,ItemOrder";
				return Crud.ApptViewCrud.SelectMany(command);
			}
			protected override List<ApptView> TableToList(DataTable table) {
				return Crud.ApptViewCrud.TableToList(table);
			}
			protected override ApptView Copy(ApptView apptView) {
				return apptView.Copy();
			}
			protected override DataTable ListToTable(List<ApptView> listApptViews) {
				return Crud.ApptViewCrud.ListToTable(listApptViews,"ApptView");
			}
			protected override void FillCacheIfNeeded() {
				ApptViews.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static ApptViewCache _apptViewCache=new ApptViewCache();

		public static List<ApptView> GetDeepCopy(bool isShort=false) {
			return _apptViewCache.GetDeepCopy(isShort);
		}

		private static ApptView GetFirstOrDefault(Func<ApptView,bool> match,bool isShort=false) {
			return _apptViewCache.GetFirstOrDefault(match,isShort);
		}

		public static List<ApptView> GetWhere(Predicate<ApptView> match,bool isShort=false) {
			return _apptViewCache.GetWhere(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(refreshCache:true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_apptViewCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool refreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),refreshCache);
				_apptViewCache.FillCacheFromTable(table);
				return table;
			}
			return _apptViewCache.GetTableFromCache(refreshCache);
		}

		public static void ClearCache() {
			_apptViewCache.ClearCache();
		}
		#endregion Cache Pattern
	}

}









