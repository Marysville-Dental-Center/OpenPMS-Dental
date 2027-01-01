using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Dunnings {
		///<summary>Gets a list of all dunnings.  Ordered by BillingType, then by AgeAccount-DaysInAdvance, then by InsIsPending, then by DunningNum.</summary>
		public static List<Dunning> Refresh(List<long> listClinicNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Dunning>>(MethodBase.GetCurrentMethod(),listClinicNums);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Statements)) {//READS-SETUP: a small list, read whole
				List<Dunning> listDunnings=Api.Rows.ApiRows.List<Dunning>();
				return Sort(listClinicNums==null || listClinicNums.Count==0 ? listDunnings : listDunnings.FindAll(x => listClinicNums.Contains(x.ClinicNum)));
			}
			string command="SELECT * FROM dunning";
			if(listClinicNums!=null && listClinicNums.Count>0) {
				command+=" WHERE ClinicNum IN ("+string.Join(",",listClinicNums)+")";
			}
			return Sort(Crud.DunningCrud.SelectMany(command));
		}

		private static List<Dunning> Sort(List<Dunning> listDunnings) {
			Meth.NoCheckMiddleTierRole();
			return listDunnings
				.OrderBy(x => x.ClinicNum) //ensures that the highest precedence is Specific Clinics > Unassigned > All Clinics
				.ThenBy(x => x.BillingType)
				.ThenBy(x => x.AgeAccount-x.DaysInAdvance)
				.ThenBy(x => x.InsIsPending)
				.ThenBy(x => x.DunningNum).ToList();//PK allows the retval to be predictable.  Works for random PKs.
		}

		///<summary></summary>
		public static long Insert(Dunning dunning) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				dunning.DunningNum=Meth.GetLong(MethodBase.GetCurrentMethod(),dunning);
				return dunning.DunningNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Statements)) {
				return Api.ApiStatements.CreateDunning(dunning);//SP-STMT: createDunning; the number is set on dunning.
			}
			return Crud.DunningCrud.Insert(dunning);
		}

		///<summary>dunningOld: the message as the window read it. Through the OpenPMS API only what differs from it is saved, and ApiFieldsChangedException when somebody else changed the same since.</summary>
		public static void Update(Dunning dunning,Dunning dunningOld){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),dunning,dunningOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Statements)) {
				Api.ApiStatements.UpdateDunning(dunning,dunningOld);//SP-STMT: updateDunning.
				return;
			}
			Crud.DunningCrud.Update(dunning);
		}

		///<summary></summary>
		public static void Delete(Dunning dunning){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),dunning);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.Statements)) {
				Api.ApiStatements.DeleteDunning(dunning.DunningNum);//SP-STMT: deleteDunning.
				return;
			}
			string command="DELETE FROM dunning" 
				+" WHERE DunningNum = "+POut.Long(dunning.DunningNum);
 			Db.NonQ(command);
		}
	}
	


}













