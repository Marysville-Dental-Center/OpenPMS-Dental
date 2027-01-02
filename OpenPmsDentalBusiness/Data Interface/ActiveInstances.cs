using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using CodeBase;
using Newtonsoft.Json.Linq;

namespace OpenPmsDentalBusiness{
	///<summary>The programs that run, as versions before 1.0 wrote them. Since then the open sessions of the OpenPMS API say it, and nothing adds a row.</summary>
	public class ActiveInstances{
		#region Get Methods
		///<summary>Returns all ActiveInstance rows from db with a DateTRecorded value newer than 4 minutes.</summary>
		public static List<ActiveInstance> GetAllResponsiveActiveInstances() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ActiveInstance>>(MethodBase.GetCurrentMethod());
			}
			DateTime dateTimeToCheck=DateTime.Now.AddMinutes(-4);
			string command="SELECT * FROM activeinstance WHERE DateTRecorded > "+POut.DateT(dateTimeToCheck);
			return Crud.ActiveInstanceCrud.SelectMany(command);
		}

		#endregion Get Methods

		#region Misc Methods
		///<summary>Runs Signalods.SetInvalid on each ActiveInstance passed in.</summary>
		public static void CloseActiveInstances(List<ActiveInstance> listActiveInstances) {
			if(listActiveInstances.IsNullOrEmpty()) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listActiveInstances);
				return;
			}
			for(int i=0;i<listActiveInstances.Count;i++) {
				Signalods.SetInvalid(InvalidType.ActiveInstance,KeyType.Undefined,listActiveInstances[i].ActiveInstanceNum);
			}
		}
		#endregion Misc Methods
	}
}