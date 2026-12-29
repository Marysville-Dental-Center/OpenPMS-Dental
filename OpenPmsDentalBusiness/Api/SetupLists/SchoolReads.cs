// READS-SETUP (docs/port-notes/READS-SETUP.md): what the dental school's windows show of its students, through the OpenPMS API.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;

namespace OpenPmsDentalBusiness.Api.SetupLists {
	public static class SchoolReads {
		///<summary>ReqStudents.RefreshOneStudent: a student's requirements by course and text, each with the patient's name and the appointment as the window shows them.</summary>
		public static DataTable GetRequirements(long provNum) {
			StudentRequirements studentRequirements=SetupListCalls.Send<StudentRequirements>(new ApiCall(ApiOperations.ListStudentRequirements) { 
				Query=new[] { KeyValuePair.Create("ProvNum",provNum.ToString(CultureInfo.InvariantCulture)) } }).Value!;
			DataTable table=new DataTable();
			foreach(string column in new[] { "appointment","course","done","patient","ReqStudentNum","requirement" }) {
				table.Columns.Add(column);
			}
			foreach(StudentRequirement studentRequirement in studentRequirements.Items) {
				DateTime dateTimeAppt=PracticeClock.FromApi(studentRequirement.AptDateTime);
				table.Rows.Add(dateTimeAppt.Year>1880 ? dateTimeAppt.ToShortDateString()+" "+dateTimeAppt.ToShortTimeString()+" "+studentRequirement.ProcDescript : "",studentRequirement.CourseID,
					studentRequirement.DateCompleted?.Year>1880 ? "X" : "",
					PatientLogic.GetNameLF(studentRequirement.LName,studentRequirement.FName,studentRequirement.Preferred,studentRequirement.MiddleI),studentRequirement.ReqStudentNum,studentRequirement.Descript);
			}
			return table;
		}
	}
}
