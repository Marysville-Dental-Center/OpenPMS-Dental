using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class AlertSubs{
		#region Get Methods
		public static List<AlertSub> GetAll() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<AlertSub>>(MethodBase.GetCurrentMethod());
			}
			string command="SELECT * FROM alertsub";
			return Crud.AlertSubCrud.SelectMany(command);
		}

		///<summary>Returns list of all AlertSubs for given userNum. Can also specify a clinicNum as well.</summary>
		public static List<AlertSub> GetAllForUser(long userNum,long clinicNum=-1) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<AlertSub>>(MethodBase.GetCurrentMethod(),userNum,clinicNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.TasksCommlog)) {//READS-SETUP
				return Api.TasksArea.AlertSubReads.GetForUser(userNum).FindAll(x => clinicNum==-1 || x.ClinicNum==clinicNum);
			}
			string command="SELECT * FROM alertsub WHERE UserNum="+POut.Long(userNum);
			if(clinicNum!=-1) {
				command+=" AND ClinicNum="+POut.Long(clinicNum);
			}
			return Crud.AlertSubCrud.SelectMany(command);
		}
		#endregion

		///<summary>Gets one AlertSub from the db.</summary>
		public static AlertSub GetOne(long alertSubNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<AlertSub>(MethodBase.GetCurrentMethod(),alertSubNum);
			}
			return Crud.AlertSubCrud.SelectOne(alertSubNum);
		}

		///<summary></summary>
		public static long Insert(AlertSub alertSub){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				alertSub.AlertSubNum=Meth.GetLong(MethodBase.GetCurrentMethod(),alertSub);
				return alertSub.AlertSubNum;
			}
			Api.TasksArea.TaskCalls.CheckDirect("AlertSubs.Insert");//MA-ROUTE-TASKS
			return Crud.AlertSubCrud.Insert(alertSub);
		}

		///<summary></summary>
		public static void Update(AlertSub alertSub){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),alertSub);
				return;
			}
			Api.TasksArea.TaskCalls.CheckDirect("AlertSubs.Update");//MA-ROUTE-TASKS
			Crud.AlertSubCrud.Update(alertSub);
		}

		///<summary></summary>
		public static void Delete(long alertSubNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),alertSubNum);
				return;
			}
			Api.TasksArea.TaskCalls.CheckDirect("AlertSubs.Delete");//MA-ROUTE-TASKS
			Crud.AlertSubCrud.Delete(alertSubNum);
		}

		///<summary>Inserts, updates, or deletes db rows to match listNew.  No need to pass in userNum, it's set before remoting role check and passed to
		///the server if necessary.  Doesn't create ApptComm items, but will delete them.  If you use Sync, you must create new Apptcomm items.</summary>
		public static bool Sync(List<AlertSub> listAlertSubsNew,List<AlertSub> listAlertSubsOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),listAlertSubsNew,listAlertSubsOld);
			}
			Api.TasksArea.TaskCalls.CheckDirect("AlertSubs.Sync");//MA-ROUTE-TASKS
			return Crud.AlertSubCrud.Sync(listAlertSubsNew,listAlertSubsOld);
		}

		///<summary>Gets all of the distinct AlertTypes across all of a user's AlertSubs.</summary>
		public static List<AlertType> GetAllAlertTypesForUser(long userNum) {
			Meth.NoCheckMiddleTierRole();
			//Get all AlertCategoryNums for the user's AlertSubs.
			List<long> listAlertCategoryNums=GetAllForUser(userNum).Select(x => x.AlertCategoryNum).ToList();
			//Get all links between the AlertCategories and AlertTypes.
			List<AlertCategoryLink> listAlertCategoryLinks=AlertCategoryLinks.GetWhere(x => listAlertCategoryNums.Contains(x.AlertCategoryNum));
			//Return all distinct AlertTypes associated to links.
			return listAlertCategoryLinks.Select(x => x.AlertType).Distinct().ToList();
		}
	}
}