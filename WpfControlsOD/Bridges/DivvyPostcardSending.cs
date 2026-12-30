// The send step of Divvy postcards (FormRecallList's E-Cards button), kept apart from the window so it can be tested: the call to the
// postcard service, and the rule that recalls or reactivations are recorded as mailed (commlog and status) only when the service says every
// postcard was sent. A call that throws, or that gives no answer, counts as a Failure, so nothing is recorded as mailed (on the .NET
// Framework build a network error used to leave the message at its default, CompletedSucessfully, and record every selected row as mailed;
// the .NET 10 stand-in of DivvyPostcardService.cs answers Failure with the O-10 text, docs/port-notes/S3b-4.md).
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.VendorDirect.ProgramLinks;

namespace OpenPmsDental.DivvyConnect {
	///<summary>The send step of Divvy postcards, for FormRecallList.</summary>
	public static class DivvyPostcardSending {
		///<summary>The names and telephone numbers of the office in a postcard's text, as on the printed postcards: a patient without a clinic has the practice's. clinic: null for none.</summary>
		public static string FillOffice(string message,Clinic clinic,string practiceTitle,string practicePhone) {
			message=ReplaceTags.ReplaceExactTag(message,"[ClinicName]",clinic==null ? practiceTitle : clinic.Abbr);
			message=ReplaceTags.ReplaceExactTag(message,"[ClinicPhone]",clinic==null ? practicePhone : clinic.Phone);
			message=ReplaceTags.ReplaceExactTag(message,"[PracticeName]",practiceTitle);
			message=ReplaceTags.ReplaceExactTag(message,"[PracticePhone]",practicePhone);
			return ReplaceTags.ReplaceExactTag(message,"[OfficePhone]",string.IsNullOrEmpty(clinic?.Phone) ? practicePhone : clinic.Phone);
		}

		///<summary>Empty when the program link has none that can be used: the service then refuses the cards, and says so.</summary>
		public static Guid GetApiKey() {
			return Guid.TryParse(ProgramLinkSecrets.GetDivvyApiKey(),out Guid guid) ? guid : Guid.Empty;
		}

		///<summary>Blank while the settings are read through the OpenPMS API, which tells no password: the connection to Divvy is to be rebuilt first (O-10).</summary>
		public static string GetPassword() {
			return ProgramProperties.GetFirstOrDefault(x => x.ProgramNum==Programs.GetProgramNum(ProgramName.Divvy) && x.PropertyDesc==ProgramLinkSecrets.DescDivvyPassword)==null ? ""
				: ProgramLinkSecrets.GetDivvyPassword();
		}

		///<summary>Runs funcSend (the service's SendPostcards) and returns its answer. An exception becomes a Failure answer whose message is the
		///exception's, and messages gets the exception's text as FormRecallList showed it; no answer at all becomes a Failure answer. Either way
		///the caller records nothing as mailed.</summary>
		public static PostcardReturnMessage Send(Func<PostcardReturnMessage> funcSend,out string messages) {
			messages="";
			PostcardReturnMessage postcardReturnMessage;
			try {
				postcardReturnMessage=funcSend();
			}
			catch(Exception ex) {
				messages+="Exception: "+ex.Message+"\r\nData: "+ex.Data+"\r\n";
				return new PostcardReturnMessage { MessageCode=MessageCode.Failure,Message=ex.Message };
			}
			if(postcardReturnMessage==null) {
				return new PostcardReturnMessage { MessageCode=MessageCode.Failure,Message="The postcard service gave no answer." };
			}
			return postcardReturnMessage;
		}

		///<summary>Runs actionRecordAsMailed (the commlogs and the recall or reactivation statuses) only when the service says every postcard was
		///sent (CompletedSucessfully), and returns whether it ran. A Failure, CompletedWithErrors or no answer records nothing.</summary>
		public static bool RecordIfAllSent(PostcardReturnMessage postcardReturnMessage,Action actionRecordAsMailed) {
			if(postcardReturnMessage==null || postcardReturnMessage.MessageCode!=MessageCode.CompletedSucessfully) {
				return false;
			}
			actionRecordAsMailed();
			return true;
		}
	}
}
