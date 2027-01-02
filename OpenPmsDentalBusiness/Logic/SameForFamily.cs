// Edit Patient, "Same for entire family": who of the family has something else, before it is replaced. Somebody may have entered it on purpose, a minute ago on another computer or years ago for a child who moved out.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>Which boxes of Edit Patient are ticked.</summary>
	public sealed class SameForFamily {
		///<summary>As many as a question can show.</summary>
		private const int NAMES_MAX=15;
		public bool IsAddress { get; set; }
		///<summary>The address and the home phone for everybody of the super family.</summary>
		public bool IsAddressOfSuperFamily { get; set; }
		public bool IsPhones { get; set; }
		public bool IsNotes { get; set; }
		public bool IsArriveEarly { get; set; }
		public bool IsBilling { get; set; }
		///<summary>Without the permission for archived patients theirs stay as they are.</summary>
		public bool IsArchivedToo { get; set; }

		///<summary>By what the members have now, not when the window opened: what a colleague typed meanwhile counts most. Nothing is read when no box is ticked. Throws ApiException without an answer.</summary>
		public List<string> ReadTexts(Patient patient,Patient patientOld) {
			if(!IsAddress && !IsAddressOfSuperFamily && !IsPhones && !IsNotes && !IsArriveEarly && !IsBilling) {
				return new List<string>();
			}
			List<Patient> listFamily=Patients.GetFamily(patient.PatNum).ListPats.ToList();
			List<string> listTexts=GetTexts(patient,patientOld,listFamily);
			if(IsAddressOfSuperFamily) {
				SameForFamily sameForFamily=new SameForFamily { IsAddress=true,IsArchivedToo=IsArchivedToo };
				listTexts.AddRange(sameForFamily.GetTexts(patient,patientOld,Patients.GetBySuperFamily(patient.SuperFamily).Where(x => !listFamily.Exists(y => y.PatNum==x.PatNum))));
			}
			return listTexts.Count<=NAMES_MAX ? listTexts : listTexts.Take(NAMES_MAX).Append(Lans.g("FormPatientEdit","and others:")+" "+(listTexts.Count-NAMES_MAX)).ToList();
		}

		///<summary>A line for each member who has something of their own that the boxes replace: neither what the patient has now (patient), nor what the patient had (patientOld) and the member simply shares. What is empty is
		///nobody's own.</summary>
		public List<string> GetTexts(Patient patient,Patient patientOld,IEnumerable<Patient> enumerableFamily) {
			List<string> listTexts=new List<string>();
			foreach(Patient member in enumerableFamily.Where(x => x.PatNum!=patient.PatNum && x.PatStatus!=PatientStatus.Deleted && (IsArchivedToo || x.PatStatus!=PatientStatus.Archived))) {
				List<string> listOwn=new List<string>();
				void Add(bool isTicked,string label,Func<Patient,string> funcGetKey,Func<Patient,string>? funcGetShown=null) {
					string own=funcGetKey(member);
					if(isTicked && own!="" && !IsSame(own,funcGetKey(patient)) && !IsSame(own,funcGetKey(patientOld))) {
						listOwn.Add(label+" "+(funcGetShown??funcGetKey)(member));
					}
				}
				Add(IsAddress || IsAddressOfSuperFamily,Lans.g("FormPatientEdit","address"),GetAddress);
				Add(IsAddress || IsAddressOfSuperFamily,Lans.g("FormPatientEdit","home phone"),x => x.HmPhone??"");
				Add(IsPhones,Lans.g("FormPatientEdit","mobile phone"),x => x.WirelessPhone??"");
				Add(IsPhones,Lans.g("FormPatientEdit","work phone"),x => x.WkPhone??"");
				Add(IsPhones,Lans.g("FormPatientEdit","texts"),x => x.TxtMsgOk==YN.Unknown ? "" : x.TxtMsgOk.ToString());
				Add(IsNotes,Lans.g("FormPatientEdit","address and phone notes"),x => x.AddrNote??"");
				Add(IsArriveEarly,Lans.g("FormPatientEdit","minutes to arrive early"),x => x.AskToArriveEarly==0 ? "" : x.AskToArriveEarly.ToString());
				Add(IsBilling,Lans.g("FormPatientEdit","billing type"),x => GetKey(x.BillingType),x => Defs.GetName(DefCat.BillingTypes,x.BillingType));
				Add(IsBilling,Lans.g("FormPatientEdit","primary provider"),x => GetKey(x.PriProv),x => Providers.GetAbbr(x.PriProv));
				Add(IsBilling,Lans.g("FormPatientEdit","secondary provider"),x => GetKey(x.SecProv),x => Providers.GetAbbr(x.SecProv));
				Add(IsBilling,Lans.g("FormPatientEdit","fee schedule"),x => GetKey(x.FeeSched),x => FeeScheds.GetDescription(x.FeeSched));
				Add(IsBilling,Lans.g("FormPatientEdit","credit type"),x => x.CreditType??"");
				if(listOwn.Count>0) {
					listTexts.Add(member.GetNameFLnoPref()+": "+string.Join("; ",listOwn));
				}
			}
			return listTexts;
		}

		private static string GetKey(long num) {
			return num==0 ? "" : num.ToString(System.Globalization.CultureInfo.InvariantCulture);
		}

		private static string GetAddress(Patient patient) {
			return string.Join(", ",new[] { patient.Address,patient.Address2,patient.City,((patient.State??"")+" "+(patient.Zip??"")).Trim(),patient.Country }.Select(x => (x??"").Trim()).Where(x => x!=""));
		}

		private static bool IsSame(string text1,string text2) {
			return string.Equals(text1.Trim(),text2.Trim(),StringComparison.OrdinalIgnoreCase);
		}
	}
}
