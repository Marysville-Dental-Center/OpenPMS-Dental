using System;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Text;
using System.Linq;
using OpenPmsDentalBusiness.Api.Clinical;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class CDSPermissions {
		//TODO: implement caching;

		public static CDSPermission GetForUser(long userNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<CDSPermission>(MethodBase.GetCurrentMethod(),userNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				return ApiRows.List(new CDSPermissionFilter { UserNum=userNum }).FirstOrDefault()??new CDSPermission();
			}
			string command="SELECT * FROM cdspermission WHERE UserNum="+POut.Long(userNum);
			CDSPermission cDSPermission=Crud.CDSPermissionCrud.SelectOne(command);
			if(cDSPermission!=null) {
				return cDSPermission;
			}
			return new CDSPermission();//return new CDS permission that has no permissions granted.
		}

		///<summary></summary>
		public static List<CDSPermission> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSPermission>>(MethodBase.GetCurrentMethod());
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Clinical)) {//READS-SETUP
				List<CDSPermission> listCDSPermissionsRead=ApiRows.List<CDSPermission>();
				AddMissing(listCDSPermissionsRead,Userods.GetDeepCopy(isShort:true).Select(x => x.UserNum));
				return listCDSPermissionsRead;
			}
			bool isRouted=ClinicalCalls.IsOn();
			if(!isRouted) {
				InsertMissingValues();
			}
			string command="SELECT * FROM cdspermission";
			List<CDSPermission> listCDSPermissions=Crud.CDSPermissionCrud.SelectMany(command);
			if(isRouted) {//MA-ROUTE-CHART: the API makes a user's row with its first save; until then the user is shown without permissions
				AddMissing(listCDSPermissions,Userods.GetDeepCopy(isShort:true).Select(x => x.UserNum));
			}
			return listCDSPermissions;
		}

		///<summary>A row for each of these users who has none, not stored: its key is the user's, below zero.</summary>
		public static void AddMissing(List<CDSPermission> listCDSPermissions,IEnumerable<long> enumerableUserNums) {
			Meth.NoCheckMiddleTierRole();
			foreach(long userNum in enumerableUserNums.Where(x => !listCDSPermissions.Exists(y => y.UserNum==x)).ToList()) {
				listCDSPermissions.Add(new CDSPermission { CDSPermissionNum=-userNum,UserNum=userNum });
			}
		}

		///<summary>Inserts one row per UserOD if they do not have one already.</summary>
		private static void InsertMissingValues() {
			Meth.NoCheckMiddleTierRole();//Private static.
			string command="SELECT * FROM userod WHERE IsHidden=0 AND UserNum NOT IN (SELECT UserNum from cdspermission)";
			List<Userod> listUserods=Crud.UserodCrud.SelectMany(command);
			CDSPermission cDSPermission;
			for(int i=0;i<listUserods.Count;i++){
				cDSPermission=new CDSPermission();
				cDSPermission.UserNum=listUserods[i].UserNum;
				CDSPermissions.Insert(cDSPermission);
			}
			return;
		}

		///<summary></summary>
		public static long Insert(CDSPermission cDSPermission) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				cDSPermission.CDSPermissionNum=Meth.GetLong(MethodBase.GetCurrentMethod(),cDSPermission);
				return cDSPermission.CDSPermissionNum;
			}
			ClinicalCalls.CheckDirect("CDSPermissions.Insert");//MA-ROUTE-CHART: EhrSetupSaves.SaveCdsPermissions
			return Crud.CDSPermissionCrud.Insert(cDSPermission);
		}

		///<summary></summary>
		public static void Update(CDSPermission cDSPermission) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),cDSPermission);
				return;
			}
			ClinicalCalls.CheckDirect("CDSPermissions.Update");
			Crud.CDSPermissionCrud.Update(cDSPermission);
		}
		
		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<CDSPermission> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<CDSPermission>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM cdspermission WHERE PatNum = "+POut.Long(patNum);
			return Crud.CDSPermissionCrud.SelectMany(command);
		}

		///<summary>Gets one CDSPermission from the db.</summary>
		public static CDSPermission GetOne(long cDSPermissionNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<CDSPermission>(MethodBase.GetCurrentMethod(),cDSPermissionNum);
			}
			return Crud.CDSPermissionCrud.SelectOne(cDSPermissionNum);
		}

		///<summary></summary>
		public static void Delete(long cDSPermissionNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),cDSPermissionNum);
				return;
			}
			string command= "DELETE FROM cdspermission WHERE CDSPermissionNum = "+POut.Long(cDSPermissionNum);
			Db.NonQ(command);
		}
		*/
	}
}