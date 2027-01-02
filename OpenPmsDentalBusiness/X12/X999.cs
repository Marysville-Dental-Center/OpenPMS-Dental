using System;
using System.Collections.Generic;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class X999:X12object{

		public X999(string messageText):base(messageText){		
		}
		
		///<summary>What the file says of each batch that it is about. In X12 lingo, the batch is known as the functional group.</summary>
		public List<X12Acknowledgment> GetAcknowledgments() {
			return X12Acknowledgment.GetAll(this,"999","IK5");
		}

		///<summary>Will return "" if unable to determine, also when the file is about several batches.  But would normally return A=Accepted or R=Rejected or P=Partially accepted if only some of the transactions were accepted.</summary>
		public string GetBatchAckCode() {
			List<X12Acknowledgment> listAcknowledgments=GetAcknowledgments();
			return listAcknowledgments.Count==1 ? listAcknowledgments[0].BatchAckCode : "";
		}

		///<summary></summary>
		public string GetHumanReadable() {
			string retVal="";
			for(int i=0;i<Segments.Count;i++) {
				if(Segments[i].SegmentID!="IK3"
					&& Segments[i].SegmentID!="IK4") {
					continue;
				}
				if(retVal != "") {//if multiple errors
					retVal+="\r\n";
				}
				if(Segments[i].SegmentID=="IK3") {
					retVal+="Segment "+Segments[i].Get(1)+": "+GetSegmentSyntaxError(Segments[i].Get(4));
				}
				if(Segments[i].SegmentID=="IK4") {
					retVal+="Element "+Segments[i].Get(1)+": "+GetElementSyntaxError(Segments[i].Get(3));
				}
				//retVal+=GetRejectReason(Segments[i].Get(3))+", "
				//	+GetFollowupAction(Segments[i].Get(4));
			}
			return retVal;
		}

		private string GetSegmentSyntaxError(string code) {
			switch(code) {
				case "1": return "Unrecognized segment ID";
				case "2": return "Unexpected segment";
				case "3": return "Required segment missing";
				case "4": return "Loop occurs over maximum times";
				case "5": return "Segment exceeds maximum use";
				case "6": return "Segment not in defined transaction set";
				case "7": return "Segment not in proper sequence";
				case "8": return "Segment has data element errors";
				case "I4": return "Implementation \"not used\" segment present";
				case "I6": return "Implementation dependent segment missing";
				case "I7": return "Implementation loop occurs under minimum times";
				case "I8": return "Implementation segment below minimum use";
				case "I9": return "Implementation dependent \"not used\" segment present";
				default: return code;//will never happen
			}
		}

		private string GetElementSyntaxError(string code) {
			switch(code) {
				case "1": return "Required data element missing";
				case "2": return "Conditional required data element missing";
				case "3": return "Too many data elements";
				case "4": return "Data element too short";
				case "5": return "Data element too long";
				case "6": return "Invalid character in data element";
				case "7": return "Invalid code value";
				case "8": return "Invalid date";
				case "9": return "Invalid time";
				case "10": return "Exclusion condition violated";
				case "12": return "Too many repetitions";
				case "13": return "Too many components";
				case "I10": return "Implementation \"not used\" data element present";
				case "I11": return "Implementation too few repetitions";
				case "I12": return "Implementation pattern match failure";
				case "I13": return "Implementation dependent \"not used\" data element present";
				case "I6": return "Code value not used in implementation";
				case "I9": return "Implementation dependent data element missing";
				default: return code;//will never happen
			}
		}
	

	}
}
