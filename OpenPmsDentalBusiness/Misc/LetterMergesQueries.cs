using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsDentalBusiness {
	public class LetterMergesQueries {

		///<summary>Throws exceptions.</summary>
		public static DataTable GetLetterMergeInfo(Patient PatCur,LetterMerge letter) {
			//Throw explicit arguement exceptions so that we can hopefully get more information as to what is actually failing for our users.
			if(PatCur==null) {
				throw new ArgumentException("Invalid patient","PatCur");
			}
			if(letter==null) {
				throw new ArgumentException("Invalid letter","letter");
			}
			if(letter.Fields==null) {
				throw new ArgumentException("Invalid letter fields","letter.Fields");
			}
			if(ImageFiles.IsOn) {
				return LetterMergeReads.Get(PatCur.PatNum,letter);
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetTable(MethodBase.GetCurrentMethod(),PatCur,letter);
			}
			//jsparks- This is messy and prone to bugs.  It needs to be reworked to work just like
			//in SheetFiller.FillFieldsInStaticText.  Just grab a bunch of separate objects
			//instead of one result row.
			string command;
			command="SELECT ";
			for(int i=0;i<letter.Fields.Count;i++) {
				if(i>0) {
					command+=",";
				}
				if(letter.Fields[i]=="NextAptNum") {
					command+="MAX(a.AptNum) NextAptNum";
				}
					//other:
				else if(letter.Fields[i]=="TPResponsPartyNameFL") {
					command+=GetNameFL("patResp")+" TPResponsPartyNameFL";
				} 
				else if(letter.Fields[i]=="TPResponsPartyAddress") {
					command+="MAX(patResp.Address) TPResponsPartyAddress";
				} 
				else if(letter.Fields[i]=="TPResponsPartyCityStZip") {
					command+=GetCityStZip("patResp","PatNum")+" TPResponsPartyCityStZip";
				} 
				else if(letter.Fields[i]=="SiteDescription") {
					command+="MAX(site.Description) SiteDescription";
				} 
				else if(letter.Fields[i]=="DateOfLastSavedTP") {
					command+=DbHelper.DtimeToDate("MAX(treatplan.DateTP)")+" DateOfLastSavedTP";
				} 
				else if(letter.Fields[i]=="DateRecallDue") {
					command+="MAX(recall.DateDue)  DateRecallDue";
				} 
				else if(letter.Fields[i]=="CarrierName") {
					command+="MAX(CarrierName) CarrierName";
				} 
				else if(letter.Fields[i]=="CarrierAddress") {
					command+="MAX(carrier.Address) CarrierAddress";
				}
				else if(letter.Fields[i]=="CarrierAddress2") {
					command+="MAX(carrier.Address2) CarrierAddress2";
				}
				else if(letter.Fields[i]=="CarrierCityStZip") {
					command+=GetCityStZip("carrier","CarrierNum")+" CarrierCityStZip";
				} 
				else if(letter.Fields[i]=="SubscriberNameFL") {
					command+=GetNameFL("patSubsc")+" SubscriberNameFL";
				} 
				else if(letter.Fields[i]=="SubscriberID") {
					command+="MAX(inssub.SubscriberID) SubscriberID";
				} 
				else if(letter.Fields[i]=="NextSchedAppt") {
					command+="MIN(appointment.AptDateTime) NextSchedAppt";
				}
				else if(letter.Fields[i]=="Age") {
					command+="MAX(patient.Birthdate) BirthdateForAge";
				}
				else if(letter.Fields[i]=="Guarantor") {
					command+=GetNameFL("patGuar")+" Guarantor";
				}
				else if(letter.Fields[i]=="GradeSchool"){
					command+="MAX(site.Description) GradeSchool";
				}
				else if(letter.Fields[i].StartsWith("referral.")) {
					command+="MAX(referral."+letter.Fields[i].Substring(9)+") "+letter.Fields[i].Substring(9);
				}
				else if(letter.Fields[i]=="Race") {//This is to accomodate the deprecated patient.Race column that no longer exists
					command+="'"+POut.String(string.Join(",",PatientRaces.GetForPatient(PatCur.PatNum).Select(x => x.Description)))+"'"+" Race";
				}
				else {
					command+="MAX(patient."+letter.Fields[i]+") "+letter.Fields[i];
				}
			}
			//Each field is the highest value of its own over all rows, so several rows of one table would mix two people. One referral, the first "from" of
			//the patient's list; and one of the latest treatment plans, the newest that names a responsible party.
			long referralNumFrom=RefAttaches.Refresh(PatCur.PatNum).FirstOrDefault(x => x.RefType==ReferralType.RefFrom)?.ReferralNum??0;
			command+=" FROM patient "
				+"LEFT JOIN referral ON referral.ReferralNum="+POut.Long(referralNumFrom)+" "
				+"LEFT JOIN appointment a ON a.PatNum=patient.PatNum AND a.ItemOrderPlanned=1 AND a.AptStatus="+POut.Int((int)ApptStatus.Planned)+" "
				+"LEFT JOIN site ON patient.SiteNum=site.SiteNum "
				+"LEFT JOIN treatplan ON treatplan.TreatPlanNum=(SELECT treatplanlast.TreatPlanNum FROM treatplan treatplanlast "
					+"WHERE treatplanlast.PatNum="+POut.Long(PatCur.PatNum)+" "
					+"ORDER BY treatplanlast.DateTP DESC,treatplanlast.ResponsParty=0,treatplanlast.TreatPlanNum DESC LIMIT 1) "
				+"LEFT JOIN patient patResp ON treatplan.ResponsParty=patResp.PatNum "
				+"LEFT JOIN recall ON recall.PatNum=patient.PatNum "
					+"AND (recall.RecallTypeNum="+POut.Long(PrefC.GetLong(PrefName.RecallTypeSpecialProphy))
					+" OR recall.RecallTypeNum="+POut.Long(PrefC.GetLong(PrefName.RecallTypeSpecialPerio))+") "
				+"LEFT JOIN patplan ON patplan.PatNum=patient.PatNum AND Ordinal=1 "
				+"LEFT JOIN inssub ON patplan.InsSubNum=inssub.InsSubNum "
				+"LEFT JOIN insplan ON inssub.PlanNum=insplan.PlanNum "
				+"LEFT JOIN carrier ON carrier.CarrierNum=insplan.CarrierNum "
				+"LEFT JOIN patient patSubsc ON patSubsc.PatNum=inssub.Subscriber "
				+"LEFT JOIN appointment ON appointment.PatNum=patient.PatNum "
					+"AND appointment.AptStatus="+POut.Long((int)ApptStatus.Scheduled)+" "
					+"AND appointment.AptDateTime > "+DbHelper.Now()+" "
				+"LEFT JOIN patient patGuar ON patGuar.PatNum=patient.Guarantor "
				+"WHERE patient.PatNum="+POut.Long(PatCur.PatNum)
				+" GROUP BY patient.PatNum";
			return Db.GetTable(command);
		}

		///<summary>"FName LName" of the patient that the query calls so.</summary>
		private static string GetNameFL(string table) {
			return GetTogether(table,"PatNum",GetPart(table,"FName"),"' '",GetPart(table,"LName"));
		}

		///<summary>"City, State Zip" of the patient or carrier that the query calls so.</summary>
		private static string GetCityStZip(string table,string columnKey) {
			return GetTogether(table,columnKey,GetPart(table,"City"),"', '",GetPart(table,"State"),"' '",GetPart(table,"Zip"));
		}

		///<summary>A column that was never filled in counts as empty (DbHelper.NameLFM): with NULL in one of them CONCAT gives nothing at all. MAX, because the query is grouped.</summary>
		private static string GetPart(string table,string column) {
			return "COALESCE(MAX("+table+"."+column+"),'')";
		}

		///<summary>NULL when the join found no row.</summary>
		private static string GetTogether(string table,string columnKey,params string[] arrayParts) {
			return "(CASE WHEN MAX("+table+"."+columnKey+") IS NULL THEN NULL ELSE "+DbHelper.Concat(arrayParts)+" END)";
		}

		///<summary>The name a letter merge field has in the data file header and so in the template's merge fields: referral fields such as
		///"referral.LName" become "RefLName"; every other field keeps its name.</summary>
		public static string GetDataFieldName(string field) {
			Meth.NoCheckMiddleTierRole();
			if(field!=null && field.StartsWith("referral.")) {
				return "Ref"+field.Substring(9);
			}
			return field??"";
		}

		///<summary>The merge values for one patient, keyed by data field name (see GetDataFieldName), from the first row of the table that
		///GetLetterMergeInfo returned (after it has been made readable). Columns are matched to the letter's fields by position, as the data file
		///does. Line breaks are kept, unlike in the tab-delimited data file.</summary>
		public static Dictionary<string,string> GetMergeValues(LetterMerge letter,DataTable tableReadable) {
			Meth.NoCheckMiddleTierRole();
			Dictionary<string,string> dictValues=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
			List<string> listFields=letter?.Fields;
			if(listFields==null) {
				return dictValues;
			}
			for(int i=0;i<listFields.Count;i++) {
				string value="";
				if(tableReadable!=null && tableReadable.Rows.Count>0 && i<tableReadable.Columns.Count) {
					value=tableReadable.Rows[0][i].ToString().Replace("\r\n","\n").Replace("\r","\n");
				}
				dictValues[GetDataFieldName(listFields[i])]=value;
			}
			return dictValues;
		}

	}
}
