using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary></summary>
	public class RxAlerts {
		///<summary>Gets a list of all RxAlerts for one RxDef.</summary>
		public static List<RxAlert> Refresh(long rxDefNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<RxAlert>>(MethodBase.GetCurrentMethod(),rxDefNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-CLINICAL: the template's own answer has them
				Api.RxDefWhole rxDefWhole;
				try {
					rxDefWhole=Api.SetupLists.SetupListCalls.Send<Api.RxDefWhole>(new Api.ApiCall(Api.ApiOperations.GetRxDefWhole) {
						PathValues=new Dictionary<string,long> { [nameof(RxDef.RxDefNum)]=rxDefNum } }).Value;
				}
				catch(Api.ApiException ex) when(ex.Status==404) {
					return new List<RxAlert>();//deleted meanwhile
				}
				if(rxDefWhole.Alerts==null) {//missing is not empty: a template without its alerts would be saved without them
					throw Api.Rows.ApiRowValues.MakeInvalidAnswer(Api.ApiOperations.GetRxDefWhole.OperationId,nameof(Api.RxDefWhole.Alerts));
				}
				return rxDefWhole.Alerts.ConvertAll(x => new RxAlert { RxAlertNum=x.RxAlertNum??0,RxDefNum=rxDefNum,DiseaseDefNum=x.DiseaseDefNum??0,AllergyDefNum=x.AllergyDefNum??0,
					MedicationNum=x.MedicationNum??0,NotificationMsg=x.NotificationMsg??"",IsHighSignificance=x.IsHighSignificance??false });
			}
			string command="SELECT * FROM rxalert WHERE RxDefNum="+POut.Long(rxDefNum);
			return Crud.RxAlertCrud.SelectMany(command);
		}

		///<summary></summary>
		public static List<RxAlert> TableToList(DataTable table) {
			Meth.NoCheckMiddleTierRole();//Calls GetTableRemotelyIfNeeded().
			return Crud.RxAlertCrud.TableToList(table);
		}

		///<summary></summary>
		public static void Update(RxAlert rxAlert) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),rxAlert);
				return;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("rxalert");
			Crud.RxAlertCrud.Update(rxAlert);
		}

		///<summary></summary>
		public static long Insert(RxAlert rxAlert) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				rxAlert.RxAlertNum=Meth.GetLong(MethodBase.GetCurrentMethod(),rxAlert);
				return rxAlert.RxAlertNum;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("rxalert");
			return Crud.RxAlertCrud.Insert(rxAlert);
		}

		///<summary></summary>
		public static void Delete(RxAlert rxAlert) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),rxAlert);
				return;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("rxalert");
			string command="DELETE FROM rxalert WHERE RxAlertNum ="+POut.Long(rxAlert.RxAlertNum);
			Db.NonQ(command);
		}
	}

}










