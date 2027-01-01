// READS-INS, piece 2 (docs/port-notes/READS-INS.md): what the older eligibility request of Edit Insurance Plan says of the patient, the subscriber and the providers. The request itself stays the
// program's own, on the practice's own connection.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Globalization;
using System.Linq;
using CodeBase;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness {
	///<summary>A person as the request names them. Immutable.</summary>
	public sealed class DciEligibilityPerson {
		public string FName { get; }
		public string LName { get; }
		///<summary>Month, day and year.</summary>
		public string Birthdate { get; }
		public bool IsFemale { get; }
		///<summary>False when the chart has none, which is stored as the first day there is.</summary>
		public bool HasBirthdate => DateTime.TryParseExact(Birthdate,"MM/dd/yyyy",CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTime birthdate) && birthdate.Year>=1880;

		public DciEligibilityPerson(string fName,string lName,string birthdate,bool isFemale) {
			FName=fName;
			LName=lName;
			Birthdate=birthdate;
			IsFemale=isFemale;
		}
	}

	///<summary>Null for who is not there. Immutable.</summary>
	public sealed class DciEligibilityValues {
		public DciEligibilityPerson? Patient { get; }
		///<summary>Whose subscription it is, not always the family's guarantor.</summary>
		public DciEligibilityPerson? Subscriber { get; }
		///<summary>The practice's default provider.</summary>
		public (string fName,string lName,long specialty,string nationalProvID)? ProviderDefault { get; }
		///<summary>The patient's primary provider.</summary>
		public (string fName,string lName)? ProviderPrimary { get; }

		private DciEligibilityValues(DciEligibilityPerson? patient,DciEligibilityPerson? subscriber,(string,string,long,string)? providerDefault,(string,string)? providerPrimary) {
			Patient=patient;
			Subscriber=subscriber;
			ProviderDefault=providerDefault;
			ProviderPrimary=providerPrimary;
		}

		///<summary>Before a request is made of them. Throws ODException, which says whose birth date the chart lacks, without a name: no request goes out with a date that is none. isOwnSubscriber: patient and
		///subscriber are one person.</summary>
		public void CheckBirthdates(bool isOwnSubscriber) {
			List<string> listLines=new List<string>();
			if(Patient!=null && !Patient.HasBirthdate) {
				listLines.Add(Lans.g("FormInsPlan","The patient has no birth date in the chart."));
			}
			if(!isOwnSubscriber && Subscriber!=null && !Subscriber.HasBirthdate) {
				listLines.Add(Lans.g("FormInsPlan","The subscriber has no birth date in the chart."));
			}
			if(listLines.Count>0) {
				throw new ODException(string.Join("\r\n",listLines)+"\r\n\r\n"+Lans.g("FormInsPlan","The request can't be sent without it. Nothing was sent."));
			}
		}

		///<summary>The request's code for how the patient is related to the subscriber: 34 for other than these three, and for nothing chosen.</summary>
		public static string GetRelationshipCode(Relat relat) {
			switch(relat) {
				case Relat.Self:
					return "18";
				case Relat.Spouse:
					return "01";
				case Relat.Child:
					return "19";
				default:
					return "34";
			}
		}

		///<summary>Through the OpenPMS API: the patient and the subscriber asked for in one question, the providers from the list in memory. Throws ODException when a value is not shown to the user, so that no request goes
		///out with a mask or a blank in its place, and ApiException.</summary>
		public static DciEligibilityValues Read(long patNum,long patNumSubscriber) {
			Meth.NoCheckMiddleTierRole();
			if(!ApiRouting.IsReadRouted(ApiArea.InsuranceSetup)) {
				return ReadFromDb(patNum,patNumSubscriber);
			}
			List<Patient> listPatients=Api.PatientsArea.PatientRows.GetMany(new[] { patNum,patNumSubscriber });
			return FromRows(listPatients.Find(x => x.PatNum==patNum),listPatients.Find(x => x.PatNum==patNumSubscriber));
		}

		///<summary>The providers are taken from the list in memory.</summary>
		public static DciEligibilityValues FromRows(Patient? patient,Patient? subscriber) {
			DciEligibilityPerson? personPatient=ToPerson(patient);
			DciEligibilityPerson? personSubscriber=ToPerson(subscriber);
			Provider? providerDefault=Providers.GetFirstOrDefault(x => x.ProvNum==PrefC.GetLong(PrefName.PracticeDefaultProv));
			Provider? providerPrimary=patient==null ? null : Providers.GetFirstOrDefault(x => x.ProvNum==patient.PriProv);
			return new DciEligibilityValues(personPatient,personSubscriber,
				providerDefault==null ? ((string,string,long,string)?)null : (providerDefault.FName,providerDefault.LName,providerDefault.Specialty,providerDefault.NationalProvID),
				providerPrimary==null ? ((string,string)?)null : (providerPrimary.FName,providerPrimary.LName));
		}

		private static DciEligibilityPerson? ToPerson(Patient? patient) {
			if(patient==null) {
				return null;
			}
			if(ApiLeftOut.IsNotKnown(patient,nameof(OpenPmsDentalBusiness.Patient.Birthdate))) {
				throw new ODException(Lans.g("FormInsPlan","The birth date is not shown to you, and the request can't be sent without it. It needs the permission")+" "
					+GroupPermissions.GetDesc(EnumPermType.PatientDOBView)+".");
			}
			return new DciEligibilityPerson(patient.FName,patient.LName,patient.Birthdate.ToString("MM/dd/yyyy",CultureInfo.InvariantCulture),patient.Gender==PatientGender.Female);
		}

		///<summary>By the questions the window has always asked.</summary>
		public static DciEligibilityValues ReadFromDb(long patNum,long patNumSubscriber) {
			Meth.NoCheckMiddleTierRole();
			DataRow? rowDefault=GetFirst(Providers.GetDefaultPracticeProvider2());
			DataRow? rowDefaultNpi=GetFirst(Providers.GetDefaultPracticeProvider3());
			DataRow? rowPrimary=GetFirst(Providers.GetPrimaryProviders(patNum));
			return new DciEligibilityValues(ToPerson(GetFirst(Patients.GetPartialPatientData(patNum))),ToPerson(GetFirst(Patients.GetPartialPatientData(patNumSubscriber))),
				rowDefault==null ? ((string,string,long,string)?)null : (GetText(rowDefault,0),GetText(rowDefault,1),PIn.Long(rowDefault[2].ToString()),rowDefaultNpi==null ? "" : GetText(rowDefaultNpi,0)),
				rowPrimary==null ? ((string,string)?)null : (GetText(rowPrimary,0),GetText(rowPrimary,1)));
		}

		private static DciEligibilityPerson? ToPerson(DataRow? dataRow) {
			return dataRow==null ? null : new DciEligibilityPerson(GetText(dataRow,0),GetText(dataRow,1),GetText(dataRow,2),GetText(dataRow,3)=="1");
		}

		private static DataRow? GetFirst(DataTable table) {
			return table.Rows.Count==0 ? null : table.Rows[0];
		}

		private static string GetText(DataRow dataRow,int idxColumn) {
			return PIn.String(dataRow[idxColumn].ToString());
		}
	}
}
