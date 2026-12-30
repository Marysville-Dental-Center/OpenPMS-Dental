using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace OpenPmsDentalBusiness {
	public class DTP271 {
		public X12Segment Segment;
		private static Dictionary<string,string> DTP01;

		public DTP271(X12Segment segment) {
			Segment=segment;
		}

		///<summary>A text that is no date is shown as it stands.</summary>
		public static string GetDateStr(string qualifier,string date) {
			if(!TryGetDates(qualifier,date,out DateTime dateFrom,out DateTime dateTo)) {
				return date;
			}
			return qualifier=="D8" ? dateFrom.ToShortDateString() : dateFrom.ToShortDateString()+"-"+dateTo.ToShortDateString();
		}

		///<summary>False when the payer's text is no date, or for a range no two dates. dateTo is dateFrom for a single date (D8).</summary>
		public static bool TryGetDates(string qualifier,string date,out DateTime dateFrom,out DateTime dateTo) {
			string[] stringArrayDates=qualifier=="D8" ? new[] { date,date } : (date??"").Split('-');
			dateTo=DateTime.MinValue;
			return TryGetDate(stringArrayDates[0],out dateFrom) && stringArrayDates.Length>1 && TryGetDate(stringArrayDates[1],out dateTo);
		}

		private static bool TryGetDate(string text,out DateTime date) {
			date=DateTime.MinValue;
			return text!=null && text.Length>=8 && DateTime.TryParseExact(text.Substring(0,8),"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out date) && date.Year>=1880;
		}

		///<summary>What the dates of an answer add to the subscriber's note in Edit Insurance Plan, in their order. The end of the plan of the subscriber's own answer goes into the window's box instead
		///(textPlanEnd, "" for none). datePlanEnd: MinValue for none. A text that is no date is left out of all of them.</summary>
		public static List<string> GetNotes(List<DTP271> listDTP271s,bool isDependent,string patName,DateTime dateToday,out DateTime datePlanEnd,out string textPlanEnd) {
			datePlanEnd=DateTime.MinValue;
			textPlanEnd="";
			List<string> listNotes=new List<string>();
			for(int i=0;i<listDTP271s.Count;i++) {
				X12Segment segment=listDTP271s[i].Segment;
				if(!TryGetDates(segment.Get(2),segment.Get(3),out DateTime dateFrom,out DateTime _)) {
					continue;
				}
				string dateStr=GetDateStr(segment.Get(2),segment.Get(3));
				bool isPlanEnd=segment.Get(1)=="347";
				if(isPlanEnd) {
					datePlanEnd=dateFrom;
				}
				if(isPlanEnd && !isDependent) {
					textPlanEnd=dateStr;
					continue;
				}
				listNotes.Add("As of "+dateToday.ToShortDateString()+" - "+patName+": "+Lans.g("FormInsPlan",GetQualifierDescript(segment.Get(1)))+", "+dateStr+"\n");
			}
			return listNotes;
		}

		public static string GetQualifierDescript(string code) {
			if(DTP01==null) {
				FillDictionaries();
			}
			if(!DTP01.ContainsKey(code)) {
				return "";
			}
			return DTP01[code];//Segment.Get(1)];
		}

		private static void FillDictionaries() {
			DTP01=new Dictionary<string,string>();
			DTP01.Add("102","Issue");
			DTP01.Add("152","Effective Date of Change");
			DTP01.Add("193","Period Start");
			DTP01.Add("194","Period End");
			DTP01.Add("198","Completion");
			DTP01.Add("290","Coordination of Benefits");
			DTP01.Add("291","Plan");
			DTP01.Add("292","Benefit");
			DTP01.Add("295","Primary Care Provider");
			DTP01.Add("304","Latest Visit or Consultation");
			DTP01.Add("307","Eligibility");
			DTP01.Add("318","Added");
			DTP01.Add("340","Consolidated Omnibus Budget Reconciliation Act (COBRA) Begin");
			DTP01.Add("341","Consolidated Omnibus Budget Reconciliation Act (COBRA) End");
			DTP01.Add("342","Premium Paid to Date Begin");
			DTP01.Add("343","Premium Paid to Date End");
			DTP01.Add("346","Plan Begin");
			DTP01.Add("347","Plan End");
			DTP01.Add("348","Benefit Begin");
			DTP01.Add("349","Benefit End");
			DTP01.Add("356","Eligibility Begin");
			DTP01.Add("357","Eligibility End");
			DTP01.Add("382","Enrollment");
			DTP01.Add("435","Admission");
			DTP01.Add("442","Date of Death");
			DTP01.Add("458","Certification");
			DTP01.Add("472","Service");
			DTP01.Add("539","Policy Effective");
			DTP01.Add("540","Policy Expiration");
			DTP01.Add("636","Date of Last Update");
			DTP01.Add("771","Status");
		}


	}
}
