using System;
using System.Collections;
using System.Data;
using System.Diagnostics;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary></summary>
	public class Questions {
		///<summary>Gets a list of all Questions for a given patient.  Sorted by ItemOrder.</summary>
		public static Question[] Refresh(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Question[]>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM question WHERE PatNum="+POut.Long(patNum)
				+" ORDER BY ItemOrder";
			return Crud.QuestionCrud.SelectMany(command).ToArray();
		}	

		///<summary>questOld: as the window read it. Through the OpenPMS API only what differs from it is saved, and ApiFieldsChangedException when somebody else changed the same since.</summary>
		public static void Update(Question quest,Question questOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),quest,questOld);
				return;
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				Api.Rows.ChangedFields.SaveRow(quest,questOld,"answer");
				return;
			}
			Crud.QuestionCrud.Update(quest);
		}

		///<summary></summary>
		public static long Insert(Question quest) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				quest.QuestionNum=Meth.GetLong(MethodBase.GetCurrentMethod(),quest);
				return quest.QuestionNum;
			}
			Api.PatientsArea.PatientCalls.CheckDirect("A new questionnaire");//MA-ROUTE-PAT
			return Crud.QuestionCrud.Insert(quest);
		}	
	}

}










