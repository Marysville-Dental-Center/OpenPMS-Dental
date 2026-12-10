using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness{
	public class X12Generator {
		///<summary>ISA06: the sender's TIN, padded to 15. X12-SENDER: the clearinghouse's Sender TIN, or the practice's TIN when it is blank
		///(X12Sender.GetSender). Upstream wrote Open Dental Inc's TIN here when the Sender TIN was blank; this fork never does.</summary>
		public static string GetISA06(X12Sender sender) {
			return Sout(sender.TIN,15,15);//Validated to be length at least 2 (clearinghouse) or 9 digits (practice).
		}

		///<summary>GS02: the sender's TIN. X12-SENDER: the clearinghouse's Sender TIN, or the practice's TIN when it is blank.</summary>
		public static string GetGS02(X12Sender sender) {
			return Sout(sender.TIN,15,2);//Validated to be length at least 2 (clearinghouse) or 9 digits (practice).
		}

		///<summary>CH-270: the 5010 interchange control header (ISA01 to ISA16, without the segment terminator), as the 837 5010 writes it and the 270
		///in 5010 for the OpenPMS API: ISA11 the repetition separator '^', ISA12 00501. s is the element separator, isa16 the component separator and
		///endSegment the segment terminator the interchange uses (they are taken out of the values). ISA09 and ISA10 are dateTimeNow's date and
		///time.</summary>
		public static string GetISA5010(Clearinghouse clearinghouseClin,X12Sender sender,int batchNum,DateTime dateTimeNow,string s,string isa16,string endSegment) {
			return "ISA"+s
				+"00"+s//ISA01 2/2 Authorization Information Qualifier: 00=No Authorization Information Present (No meaningful information in ISA02).
				+SoutSeparated(clearinghouseClin.ISA02,10,10,false,s,isa16,endSegment)+s//ISA02 10/10 Authorization Information: Blank
				+"00"+s//ISA03 2/2 Security Information Qualifier: 00=No Security Information Present (No meaningful information in ISA04).
				+SoutSeparated(clearinghouseClin.ISA04,10,10,false,s,isa16,endSegment)+s//ISA04 10/10 Security Information: Blank
				+clearinghouseClin.ISA05+s//ISA05 2/2 Interchange ID Qualifier: ZZ=mutually defined. 30=TIN. Validated
				+GetISA06(sender)+s//ISA06 15/15 Interchange Sender ID: Sender ID(TIN): the clearinghouse's Sender TIN, or the practice's TIN.
				+clearinghouseClin.ISA07+s//ISA07 2/2 Interchange ID Qualifier: ZZ=mutually defined. 30=TIN. Validated
				+SoutSeparated(clearinghouseClin.ISA08,15,15,true,s,isa16,endSegment)+s//ISA08 15/15 Interchange Receiver ID: Validated to make sure length is at least 2.
				+dateTimeNow.ToString("yyMMdd",CultureInfo.InvariantCulture)+s//ISA09 6/6 Interchange Date: today's date.
				+dateTimeNow.ToString("HHmm",CultureInfo.InvariantCulture)+s//ISA10 4/4 Interchange Time: current time
				+"^"+s//ISA11 1/1 Repetition Separator:
				+"00501"+s//ISA12 5/5 Interchange Control Version Number:
				+batchNum.ToString(CultureInfo.InvariantCulture).PadLeft(9,'0')+s//ISA13 9/9 Interchange Control Number:
				+"0"+s//ISA14 1/1 Acknowledgement Requested: 0=No Interchange Acknowledgment Requested.
				+clearinghouseClin.ISA15+s//ISA15 1/1 Interchange Usage Indicator: T=Test, P=Production. Validated.
				+isa16;//ISA16 1/1 Component Element Separator:
		}

		///<summary>CH-270: the 837 5010 writer's scrubber for data element type "AN", moved here with its ISA (GetISA5010) and used by the 270 in 5010:
		///capitals, the interchange's own separators taken out, only the X12 basic characters and '#' kept ('_' when hasUnderscores), trimmed, then cut
		///to maxL and padded to minL (-1: neither).</summary>
		public static string SoutSeparated(string inputStr,int maxL,int minL,bool hasUnderscores,string s,string isa16,string endSegment) {
			string retStr=(inputStr??"").ToUpper();//an unset field (null) as empty, as the database has it
			retStr=retStr.Replace(s,"");//Remove any instances of data element separator in inputStr to protect integrity of overall output.
			retStr=retStr.Replace(isa16,"");//Remove any instances of data component separator in inputStr to protect integrity of overall output.
			retStr=retStr.Replace(endSegment,"");//Remove any instances of segment separator in inputStr to protect integrity of overall output.
			retStr=Regex.Replace(retStr,"[^\\w!\"&'\\(\\)\\+,-\\./;\\?= #]","");//[](any single char)^(that is not)\w(A-Z or 0-9) or one of these chars.
			if(!hasUnderscores) {
				retStr=Regex.Replace(retStr,"[_]","");//replaces _
			}
			retStr=retStr.Trim();//removes leading and trailing spaces.
			if(maxL!=-1 && retStr.Length>maxL) {
				retStr=retStr.Substring(0,maxL);
			}
			if(minL!=-1 && retStr.Length<minL) {
				retStr=retStr.PadRight(minL,' ');
			}
			return retStr;
		}

		///<summary>Returns the Provider Taxonomy code for the given specialty. Always 10 characters, validated.</summary>
		public static string GetTaxonomy(Provider provider){
			if(provider.TaxonomyCodeOverride!=""){
				return provider.TaxonomyCodeOverride;
			}
			string spec="1223G0001X";//general
			Def provSpec=Defs.GetDef(DefCat.ProviderSpecialties,provider.Specialty);
			if(provSpec==null) {
				return spec;
			}
			switch(provSpec.ItemName) {
				case "General": spec="1223G0001X"; break;
				case "Hygienist": spec="124Q00000X"; break;
				case "PublicHealth": spec="1223D0001X"; break;
				case "Endodontics": spec="1223E0200X"; break;
				case "Pathology": spec="1223P0106X"; break;
				case "Radiology": spec="1223X0008X"; break;
				case "Surgery": spec="1223S0112X"; break;
				case "Ortho": spec="1223X0400X"; break;
				case "Pediatric": spec="1223P0221X"; break;
				case "Perio": spec="1223P0300X"; break;
				case "Prosth": spec="1223P0700X"; break;
				case "Denturist": spec="122400000X"; break;
				case "Assistant": spec="126800000X"; break;
				case "LabTech": spec="126900000X"; break;
			}
			return spec;
		}

		///<summary>Converts any string to an acceptable format for X12. Converts to all caps and strips off all invalid characters. Optionally shortens the string to the specified length and/or makes sure the string is long enough by padding with spaces.</summary>
		public static string Sout(string inputStr,int maxL,int minL) {
			string retStr=inputStr.ToUpper();
			//Debug.Write(retStr+",");
			retStr=Regex.Replace(retStr,//replaces characters in this input string
				//Allowed: !"&'()+,-./;?=(space)#   # is actually part of extended character set
				"[^\\w!\"&'\\(\\)\\+,-\\./;\\?= #]",//[](any single char)^(that is not)\w(A-Z or 0-9) or one of the above chars.
				"");
			retStr=Regex.Replace(retStr,"[_]","");//replaces _
			if(maxL!=-1) {
				if(retStr.Length>maxL) {
					retStr=retStr.Substring(0,maxL);
				}
			}
			if(minL!=-1) {
				if(retStr.Length<minL) {
					retStr=retStr.PadRight(minL,' ');
				}
			}
			//Debug.WriteLine(retStr);
			return retStr;
		}
	}
}
