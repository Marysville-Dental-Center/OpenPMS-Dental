using System;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using CodeBase;

namespace OpenPmsDentalBusiness {
	public class ReplaceTags {
		//Tags are filled in one after the other, and a value is never filled in itself, also when it is the name of a tag: until Finish, its '[' is one of the characters
		//Unicode keeps for use inside a program, and another one stands on both its sides.
		private const char MARK_BRACKET='\uFDD0';
		private const char MARK_EDGE='\uFDD1';

		///<summary>Replaces one individual tag, such as [NameF]. Case insensitive. emailType is the kind of the text: the value shows as it is written in each of them
		///(GetValue). The text goes through Finish after its last tag.</summary>
		public static void ReplaceOneTag(StringBuilder stringBuilder,string tagToReplace,string replaceWith,EmailType emailType) {
			string text=stringBuilder.ToString();
			stringBuilder.Clear();
			stringBuilder.Append(Regex.Replace(text,Regex.Escape(tagToReplace),x => GetValue(replaceWith,text,x.Index,emailType),RegexOptions.IgnoreCase));
		}

		///<summary>ReplaceOneTag for a tag that is only replaced as it is written, with its capitals. Finish comes after the last one here too.</summary>
		public static string ReplaceExactTag(string message,string tagToReplace,string replaceWith,EmailType emailType=EmailType.Regular) {
			if(emailType==EmailType.Regular) {
				return message.Replace(tagToReplace,Mark(replaceWith));
			}
			return Regex.Replace(message,Regex.Escape(tagToReplace),x => GetValue(replaceWith,message,x.Index,emailType));
		}

		///<summary>Replaces a tag with a part of the template that is kept elsewhere, such as the disclaimer, and one tag of that part with its value. The tags of the part
		///that are filled in after this are filled in there too.</summary>
		public static void ReplaceOneTagWithTemplate(StringBuilder stringBuilder,string tagToReplace,string template,string tagInTemplate,string value,EmailType emailType) {
			string text=stringBuilder.ToString();
			stringBuilder.Clear();
			stringBuilder.Append(Regex.Replace(text,Regex.Escape(tagToReplace),match => {
				string textBefore=text.Substring(0,match.Index);
				return Regex.Replace(template,Regex.Escape(tagInTemplate),x => GetValue(value,textBefore+template,textBefore.Length+x.Index,emailType),RegexOptions.IgnoreCase);
			},RegexOptions.IgnoreCase));
		}

		///<summary>The text as it is used, after its last tag. isLast false: other tags are filled in after these, and the caller finishes the text.</summary>
		public static string Finish(string text,bool isLast=true) {
			return isLast ? text?.Replace(MARK_BRACKET,'[').Replace(MARK_EDGE.ToString(),"") : text;
		}

		///<summary>A value on its way into a text whose other tags are still to be filled in.</summary>
		public static string Mark(string value) {
			return string.IsNullOrEmpty(value) ? "" : MARK_EDGE+value.Replace('[',MARK_BRACKET)+MARK_EDGE;
		}

		///<summary>What stands in the text for the value: the value itself in plain text, markup that shows it in the markup of an HTML e-mail, encoded in finished
		///HTML. index is the place of its tag.</summary>
		private static string GetValue(string value,string text,int index,EmailType emailType) {
			if(string.IsNullOrEmpty(value)) {
				return "";
			}
			switch(emailType) {
				case EmailType.Html:
					return Mark(MarkupEdit.ToPlainMarkupValue(value,text.Substring(0,index).Replace(MARK_EDGE.ToString(),"")));
				case EmailType.RawHtml:
					return Mark(WebUtility.HtmlEncode(value).Replace("[","&#91;"));//neither a picture of the e-mail pictures' folder nor a tag
				default:
					return Mark(value);
			}
		}

		///<summary>Replaces all user fields in the given message with the supplied userod's information.  Returns the resulting string.
		///Only works if the current user has a linked provider or employee, otherwise the replacements will be blank.
		///Replaces: [UserNameF], [UserNameL], [UserNameFL]. </summary>
		public static string ReplaceUser(string message,Userod userod,EmailType emailType=EmailType.Regular,bool isLast=true) {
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
			return ReplaceTags.Finish(retVal,isLast);
		}

		///<summary>Replaces all miscellaneous fields in the given message.  Returns the resulting string.
		///Replaces: [CurrentMonth], [ClinicNumCur] (the currently selected clinic, as program links replace it; 0 when clinics are off).</summary>
		public static string ReplaceMisc(string message,EmailType emailType=EmailType.Regular,bool isLast=true) {
			string retVal=message;
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[CurrentMonth]",DateTime.Today.ToString("MMMM"),emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ClinicNumCur]",Clinics.ClinicNum.ToString(),emailType);
			return ReplaceTags.Finish(retVal,isLast);
		}
	}
}
