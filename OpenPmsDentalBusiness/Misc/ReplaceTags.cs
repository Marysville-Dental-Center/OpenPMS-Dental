using System;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public class ReplaceTags {
		///<summary>Replaces one individual tag, such as [NameF]. Case insensitive. emailType is the kind of the text: the value shows as it is written in each of them
		///(GetValue).</summary>
		public static void ReplaceOneTag(StringBuilder stringBuilder,string tagToReplace,string replaceWith,EmailType emailType) {
			string text=stringBuilder.ToString();
			stringBuilder.Clear();
			stringBuilder.Append(Regex.Replace(text,Regex.Escape(tagToReplace),x => GetValue(replaceWith,text,x.Index,emailType),RegexOptions.IgnoreCase));
		}

		///<summary>ReplaceOneTag for a tag that is only replaced as it is written, with its capitals.</summary>
		public static string ReplaceExactTag(string message,string tagToReplace,string replaceWith,EmailType emailType) {
			return Regex.Replace(message,Regex.Escape(tagToReplace),x => GetValue(replaceWith,message,x.Index,emailType));
		}

		///<summary>What stands in the text for the value: the value itself in plain text, markup that shows it in the markup of an HTML e-mail, encoded in finished
		///HTML. index is the place of its tag.</summary>
		private static string GetValue(string value,string text,int index,EmailType emailType) {
			if(string.IsNullOrEmpty(value)) {
				return "";
			}
			switch(emailType) {
				case EmailType.Html:
					return MarkupEdit.ToPlainMarkupValue(value,text.Substring(0,index));
				case EmailType.RawHtml:
					return WebUtility.HtmlEncode(value).Replace("[","&#91;");//neither a picture of the e-mail pictures' folder nor a tag
				default:
					return value;
			}
		}

		///<summary>Replaces all user fields in the given message with the supplied userod's information.  Returns the resulting string.
		///Only works if the current user has a linked provider or employee, otherwise the replacements will be blank.
		///Replaces: [UserNameF], [UserNameL], [UserNameFL]. </summary>
		public static string ReplaceUser(string message,Userod userod,EmailType emailType=EmailType.Regular) {
			string retVal=message;
			string userNameF="";
			string userNameL="";
			if (userod.ProvNum!=0) {
				Provider prov=Providers.GetProv(userod.ProvNum);
				userNameF=prov.FName;
				userNameL=prov.LName;
			}
			else if (userod.EmployeeNum!=0) {
				Employee emp=Employees.GetEmp(userod.EmployeeNum);
				userNameF=emp.FName;
				userNameL=emp.LName;
			}
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[UserNameF]",userNameF,emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[UserNameL]",userNameL,emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[UserNameFL]",Patients.GetNameFL(userNameL, userNameF, "", ""),emailType);
			return retVal;
		}

		///<summary>Replaces all miscellaneous fields in the given message.  Returns the resulting string.
		///Replaces: [CurrentMonth], [ClinicNumCur] (the currently selected clinic, as program links replace it; 0 when clinics are off).</summary>
		public static string ReplaceMisc(string message,EmailType emailType=EmailType.Regular) {
			string retVal=message;
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[CurrentMonth]",DateTime.Today.ToString("MMMM"),emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ClinicNumCur]",Clinics.ClinicNum.ToString(),emailType);
			return retVal;
		}
	}
}
