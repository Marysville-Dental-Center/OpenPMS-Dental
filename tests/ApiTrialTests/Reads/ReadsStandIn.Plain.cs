// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the plain reads of the stand-in: a row by its key, a patient's family, and the patients' list, which has no deleted ones and hides what the user may not see.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using MySqlConnector;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;
using Patient=OpenPmsDentalBusiness.Patient;

namespace ApiTrialTests.Reads {
	public sealed partial class ReadsStandIn {
		private static readonly ApiRowTable _tablePatient=ApiRowTables.Get(typeof(Patient));

		///<summary>Null for another operation.</summary>
		private JsonObject? AnswerPlain(MySqlConnection mySqlConnection,ApiOperation apiOperation,string path,Dictionary<string,string> dictQuery) {
			if(apiOperation==ApiOperations.GetPatientFamily) {
				long patNum=GetKeyOf(path);
				List<Patient> listPatients=GetRows<Patient>(mySqlConnection,"SELECT family.* FROM patient INNER JOIN patient family ON family.Guarantor=patient.Guarantor WHERE patient.PatNum="+patNum
					+" AND patient.PatStatus!="+(int)PatientStatus.Deleted+" ORDER BY family.PatNum!=family.Guarantor,family.Birthdate,family.PatNum");
				return listPatients.Count==0 ? MakeGone() : new JsonObject { ["Guarantor"]=listPatients[0].Guarantor,["SuperFamily"]=ToKey(listPatients[0].SuperFamily),
					["Members"]=ToArray(listPatients.Select(x => HideOfPatient(mySqlConnection,ApiRowValues.ToJson(_tablePatient,x)))) };
			}
			if(apiOperation.OperationId==_tablePatient.List!.OperationId) {
				Dictionary<string,string> dictQueryPatients=new Dictionary<string,string>(dictQuery,StringComparer.Ordinal);
				if(!dictQuery.ContainsKey("PatStatus")) {
					dictQueryPatients["PatStatus"]=string.Join(",",Enum.GetValues<PatientStatus>().Where(x => x!=PatientStatus.Deleted));
				}
				JsonObject jsonObject=MakePage(mySqlConnection,_tablePatient,dictQueryPatients);
				foreach(JsonObject jsonObjectItem in jsonObject["Items"]!.AsArray().OfType<JsonObject>()) {
					HideOfPatient(mySqlConnection,jsonObjectItem);
				}
				return jsonObject;
			}
			ApiRowTable? apiRowTable=ApiRowTables.All.FirstOrDefault(x => x.Get?.OperationId==apiOperation.OperationId);
			if(apiRowTable==null) {
				return null;
			}
			TableBase? row=GetRows(mySqlConnection,apiRowTable.TypeRow,"SELECT * FROM "+apiRowTable.TableName+" WHERE "+apiRowTable.Key+"="+GetKeyOf(path)).FirstOrDefault();
			if(row==null) {
				return MakeGone();
			}
			JsonObject jsonObjectRow=ApiRowValues.ToJson(apiRowTable,row);
			return row is Patient ? HideOfPatient(mySqlConnection,jsonObjectRow) : jsonObjectRow;
		}

		private static long GetKeyOf(string path) {
			return long.Parse(path.Split('/')[2],CultureInfo.InvariantCulture);
		}

		///<summary>By the user's rights alone: the practice's own masks are the program's.</summary>
		private JsonObject HideOfPatient(MySqlConnection mySqlConnection,JsonObject jsonObject) {
			if(!HasRight(mySqlConnection,nameof(EnumPermType.PatientDOBView))) {
				jsonObject.Remove(nameof(Patient.Birthdate));
			}
			string ssn=(string?)jsonObject[nameof(Patient.SSN)]??"";
			if(ssn.Length>4 && !HasRight(mySqlConnection,nameof(EnumPermType.PatientSSNView))) {
				jsonObject[nameof(Patient.SSN)]=new string('x',ssn.Length-4)+ssn.Substring(ssn.Length-4);
			}
			return jsonObject;
		}
	}
}
