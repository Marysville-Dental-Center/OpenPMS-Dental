// PLAIN-READS (docs/port-notes/PLAIN-READS.md): the plain readers of the data layer, a record or a patient's records as they stand in the table: every column of each row, both ways, for every user of the
// trial. What the user may not see is not known in the API's row, and is taken out of the database's here.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.PatientsArea;
using Patient=OpenPmsDentalBusiness.Patient;

namespace ApiTrialTests.Reads {
	public static class PlainReads {
		///<summary>Nobody has it.</summary>
		private const long NOBODY=999999999;
		private static readonly EnumPermType[] _arrayRightsPatient={ EnumPermType.FamilyModule,EnumPermType.AppointmentsModule,EnumPermType.ChartModule,EnumPermType.AccountModule,EnumPermType.TPModule };

		public static IEnumerable<ReadTrial> Get() {
			return GetPatients();
		}

		#region Patients
		private static IEnumerable<ReadTrial> GetPatients() {
			yield return MakePatients("Patients.GetPat",new[] { "PatientRows.IsOn" },new[] { ApiOperations.GetPatient },x => ToList(Patients.GetPat(x)));
			yield return MakePatients("Patients.GetLim",Array.Empty<string>(),new[] { ApiOperations.GetPatient },x => ToList(Patients.GetLim(x)),PatientRows.ColumnsLim.ToArray());
			yield return MakePatients("Family.GetLim",Array.Empty<string>(),new[] { ApiOperations.GetPatient },x => ToList(Family.GetLim(x)),GetColumnsLim(false));
			//The other rights that a patient's own row is given for are not enough for the family (PLAIN-READS, "Rights").
			yield return new ReadTrial("Patients.GetFamily") { Operations=new[] { ApiOperations.GetPatientFamily },Rights=new[] { EnumPermType.FamilyModule },
				Cases=x => FamilyReads.GetPatNums(x).Select(y => MakeCase("PatNum "+y,() => Patients.GetFamily(y).ListPats)) };
			yield return new ReadTrial("Patients.GetFamilies") { Operations=new[] { ApiOperations.ListPatients },Rights=_arrayRightsPatient,
				Cases=x => MakeForMany(x,false,y => Patients.GetFamilies(y).SelectMany(z => z.ListPats)) };
			yield return new ReadTrial("Patients.GetLimForPats") { Operations=new[] { ApiOperations.ListPatients },Rights=_arrayRightsPatient,
				Cases=x => MakeForMany(x,true,y => Patients.GetLimForPats(y),GetColumnsLim(false)) };
			yield return new ReadTrial("Patients.GetLimForPats, with the clinic") { Operations=new[] { ApiOperations.ListPatients },Rights=_arrayRightsPatient,
				Cases=x => MakeForMany(x,false,y => Patients.GetLimForPats(y,doIncludeClinicNum:true),GetColumnsLim(true)) };
			yield return new ReadTrial("Patients.GetMultPats") { Operations=new[] { ApiOperations.ListPatients },Rights=_arrayRightsPatient,
				Cases=x => MakeForMany(x,true,y => Patients.GetMultPats(y)) };
		}

		private static string[] GetColumnsLim(bool hasClinicNum) {
			return PatientRows.ColumnsLim.Where(x => x!=nameof(Patient.Birthdate) && (hasClinicNum || x!=nameof(Patient.ClinicNum))).ToArray();
		}

		private static IEnumerable<Patient> ToList(Patient? patient) {
			return patient==null ? Array.Empty<Patient>() : new[] { patient };
		}

		private static ReadTrial MakePatients(string name,string[] arrayCovers,ApiOperation[] arrayOperations,Func<long,IEnumerable<Patient>> funcRead,params string[] arrayColumns) {
			return new ReadTrial(name) { Covers=arrayCovers,Operations=arrayOperations,Rights=_arrayRightsPatient,
				Cases=x => FamilyReads.GetPatNums(x).Append(NOBODY).Select(y => MakeCase("PatNum "+y,() => funcRead(y),arrayColumns)) };
		}

		///<summary>Of each kind, with nobody among them; and more than one question takes.</summary>
		private static IEnumerable<ReadCase> MakeForMany(ReadData readData,bool isEverybody,Func<List<long>,IEnumerable<Patient>> funcRead,params string[] arrayColumns) {
			List<long> listPatNums=FamilyReads.GetPatNums(readData).Append(NOBODY).ToList();
			yield return MakeCase("of each kind",() => funcRead(listPatNums.ToList()),arrayColumns);
			if(isEverybody) {
				List<long> listEverybody=readData.GetNums("SELECT PatNum FROM patient ORDER BY PatNum DESC LIMIT 2500");
				yield return MakeCase("everybody",() => funcRead(listEverybody.ToList()),arrayColumns);
			}
		}

		private static ReadCase MakeCase(string name,Func<IEnumerable<Patient>> funcRead,params string[] arrayColumns) {
			return new ReadCase(name,() => Show(funcRead(),isRouted:false,arrayColumns),() => Show(funcRead(),isRouted:true,arrayColumns)) {
				Rules=new ReadRules { Keys={ [ReadResult.NAME]="PatNum" } } };
		}

		private static DataTable Show(IEnumerable<Patient> enumerablePatients,bool isRouted,string[] arrayColumns) {
			DataTable table=FamilyReads.MakeRows("Patients",enumerablePatients,arrayColumns);
			foreach(DataRow dataRow in table.Rows) {
				dataRow[nameof(Patient.SSN)]=Patients.SSNFormatHelper(dataRow[nameof(Patient.SSN)] as string??"",!isRouted && !Security.IsAuthorized(EnumPermType.PatientSSNView,true));
				if(!isRouted && table.Columns.Contains(nameof(Patient.Birthdate)) && (long)dataRow[nameof(Patient.PatNum)]>0 && !Security.IsAuthorized(EnumPermType.PatientDOBView,true)) {
					dataRow[nameof(Patient.Birthdate)]=ReadTable.NOT_KNOWN;
				}
			}
			return table;
		}
		#endregion Patients
	}
}
