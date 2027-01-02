using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Data;
using System.Reflection;
using OpenPmsDentalBusiness.HL7;
using System.Linq;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class HL7Msgs{
		public static List<HL7Msg> GetOnePending(){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<HL7Msg>>(MethodBase.GetCurrentMethod());
			}
			string command="SELECT * FROM hl7msg WHERE HL7Status="+POut.Long((int)HL7MessageStatus.OutPending)+" "+DbHelper.LimitAnd(1);
			return Crud.HL7MsgCrud.SelectMany(command);//Just 0 or 1 item in list for now.
		}

		///<summary>This will retrieve the hl7msg object from the database using the primary key Hl7MsgNum.  Used primarily for getting the MsgText of the referenced message, since we do not want to get that potentially large data unless we specifically need it.</summary>
		public static HL7Msg GetOne(long hl7MsgNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<HL7Msg>(MethodBase.GetCurrentMethod(),hl7MsgNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				return ApiRows.Get<HL7Msg>(hl7MsgNum);
			}
			string command="SELECT * FROM hl7msg WHERE HL7MsgNum="+POut.Long(hl7MsgNum);
			return Crud.HL7MsgCrud.SelectOne(command);
		}

		///<summary>When called we will make sure to send a startDate and endDate.  Status parameter 0:All, 1:OutPending, 2:OutSent, 3:OutFailed, 4:InProcessed, 5:InFailed.  This will not return hl7msg.MsgText due to large size of text of many messages.  To see the message text of one of the returned rows, use GetOne(long hl7MsgNum) above.</summary>
		public static List<HL7Msg> GetHL7Msgs(DateTime dateStart,DateTime dateEnd,long patNum,int status) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<HL7Msg>>(MethodBase.GetCurrentMethod(),dateStart,dateEnd,patNum,status);
			}
			//join with the patient table so we can display patient name instead of PatNum
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.SetupLists)) {//READS-SETUP
				if(dateEnd.Year<1880) {
					return new List<HL7Msg>();
				}
				List<HL7Msg> listHL7Msgs=ApiRows.List(new HL7MsgFilter { DateStart=dateStart.Year<1880 ? (DateTime?)null : dateStart,DateEnd=dateEnd,PatNum=patNum>0 ? patNum : (long?)null,
					HL7Status=status>0 ? (HL7MessageStatus)(status-1) : (HL7MessageStatus?)null });
				listHL7Msgs.ForEach(x => x.MsgText="");
				return listHL7Msgs.OrderBy(x => x.DateTStamp).ThenBy(x => x.HL7MsgNum).ToList();
			}
			string command=@"SELECT HL7MsgNum,HL7Status,'' AS MsgText,AptNum,DateTStamp,PatNum,Note	"
				+"FROM hl7msg	WHERE "+DbHelper.DtimeToDate("hl7msg.DateTStamp")+" BETWEEN "+POut.Date(dateStart)+" AND "+POut.Date(dateEnd)+" ";
			if(patNum>0) {
				command+="AND hl7msg.PatNum="+POut.Long(patNum)+" ";
			}
			if(status>0) {
				command+="AND hl7msg.HL7Status="+POut.Long(status-1)+" ";//minus 1 because 0=All but our enum starts at 0
			}
			command+="ORDER BY hl7msg.DateTStamp";
			return Crud.HL7MsgCrud.SelectMany(command);
		}

		///<summary>Gets the message control ID of the message we are attempting to send, for TCP/IP acknowledgment.</summary>
		public static string GetControlId(HL7Msg hL7Msg) {
			string retval="";
			if(hL7Msg==null) {
				return retval;
			}
			int controlIdOrder=0;
			MessageHL7 messageHL7=new MessageHL7(hL7Msg.MsgText);//creates the segments
			HL7Def hL7Def=HL7Defs.GetOneDeepEnabled();
			if(hL7Def==null) {
				return retval;
			}
			HL7DefMessage hL7DefMessage=null;
			for(int i=0;i<hL7Def.hl7DefMessages.Count;i++) {
				if(hL7Def.hl7DefMessages[i].MessageType==messageHL7.MsgType) {
					hL7DefMessage=hL7Def.hl7DefMessages[i];
					break;
				}
			}
			if(hL7DefMessage==null) {//No message definition for this type of message in the enabled def
				return retval;
			}
			for(int s=0;s<hL7DefMessage.ListHL7DefSegments.Count;s++) {//get MSH segment
				if(hL7DefMessage.ListHL7DefSegments[s].SegmentName!=SegmentNameHL7.MSH) {
					continue;
				}
				for(int f=0;f<hL7DefMessage.ListHL7DefSegments[s].hl7DefFields.Count;f++) {//find messageControlId field in MSH segment def
					if(hL7DefMessage.ListHL7DefSegments[s].hl7DefFields[f].FieldName=="messageControlId") {
						controlIdOrder=hL7DefMessage.ListHL7DefSegments[s].hl7DefFields[f].OrdinalPos;
						break;
					}
				}
				break;
			}
			if(controlIdOrder==0) {//No messageControlId defined for this MSH segment
				return retval;
			}
			for(int i=0;i<messageHL7.Segments.Count;i++) {//get control ID from message located in MSH segment with field determined above
				if(messageHL7.Segments[i].Name==SegmentNameHL7.MSH) {
					retval=messageHL7.Segments[i].Fields[controlIdOrder].ToString();
					break;
				}
			}
			return retval;
		}

		///<summary>A test's log instead of ApiLog's.</summary>
		public static Action<string> ActionLogOverride;

		///<summary>What a window says when staff asked for a message that cannot be written.</summary>
		public const string NOT_WRITTEN="The message for the other program was not sent: Open PMS on this computer works without access to the database, which HL7 messages need.";

		///<summary>docs/specs/api-hl7.md, section 5.1: after a save, whether a message about it goes to the other program: an HL7 definition is enabled and the message can be
		///written (CanBeWritten). Asked before the message is built, because building it reads the database. False where the OpenPMS API exchanges the messages: it writes this one with the save.</summary>
		public static bool IsToBeSent(long patNum,long aptNum) {
			return HL7Defs.IsExistingHL7Enabled() && !Api.Hl7.Hl7Calls.IsExchanged(Api.Hl7Exchange.Definition) && CanBeWritten(patNum,aptNum);
		}

		///<summary>False in a program without access to the database, with one line in the log (numbers only), so that a save that went through never ends in an error.
		///Hl7InterfaceGuard keeps a practice whose messages need the database on the version before; this is only the safety net behind it.</summary>
		public static bool CanBeWritten(long patNum,long aptNum) {
			if(HasDatabaseAccess()) {
				return true;
			}
			WriteLog("HL7: no message was written for PatNum "+POut.Long(patNum)+", AptNum "+POut.Long(aptNum)+": this program has no access to the database.");
			return false;
		}

		internal static bool HasDatabaseAccess() {
			return RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT || DataConnectionBase.DataConnection.HasDatabaseConnection;
		}

		internal static void WriteLog(string line) {
			(ActionLogOverride??Api.ApiLog.Write)(line);
		}

		///<summary>Writes nothing and returns 0 in a program without access to the database (CanBeWritten).</summary>
		public static long Insert(HL7Msg hL7Msg) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				hL7Msg.HL7MsgNum=Meth.GetLong(MethodBase.GetCurrentMethod(),hL7Msg);
				return hL7Msg.HL7MsgNum;
			}
			if(!CanBeWritten(hL7Msg.PatNum,hL7Msg.AptNum)) {
				return 0;
			}
			return Crud.HL7MsgCrud.Insert(hL7Msg);
		}

		///<summary></summary>
		public static void Update(HL7Msg hL7Msg) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),hL7Msg);
				return;
			}
			Crud.HL7MsgCrud.Update(hL7Msg);
		}

		///<summary>The note alone, as the message window edits it: the HL7 service may have sent the message meanwhile, and writing the whole row would set it
		///back to pending and send it again. hL7MsgShown: the message as the window read it. Through the OpenPMS API ApiFieldsChangedException when somebody else wrote another note since; afterwards it has
		///the note that is stored.</summary>
		public static void UpdateNote(HL7Msg hL7MsgShown,string note) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),hL7MsgShown,note);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.ApiSetupRecords.SetHL7MsgNote(hL7MsgShown,note);
				return;
			}
			HL7Msg hL7MsgOld=GetOne(hL7MsgShown.HL7MsgNum);//as it is now: only the note differs, so only the note is written
			if(hL7MsgOld==null) {
				return;
			}
			HL7Msg hL7Msg=hL7MsgOld.Copy();
			hL7Msg.Note=note;
			Crud.HL7MsgCrud.Update(hL7Msg,hL7MsgOld);
		}

		///<summary>This is only used when using eCW tight or full to determine whether the Finish&amp;Send button should say Revise instead in FormApptEdit.  Finds hl7msg entries with matching AptNum and HL7Status of OutSent or OutPending.  If any exist, this returns true, otherwise false.</summary>
		public static bool MessageWasSent(long aptNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),aptNum);
			}
			//Any outbound messages in eCW tight and full are DFT messages
			//so if there is an OutSent or OutPending messages with matching AptNum, the button should say Revise so we will return true if count>0
			string command="SELECT COUNT(*) FROM hl7msg WHERE AptNum="+POut.Long(aptNum)+" "
				+"AND (HL7Status="+POut.Int((int)HL7MessageStatus.OutSent)+" OR HL7Status="+POut.Int((int)HL7MessageStatus.OutPending)+")";
			if(Db.GetCount(command)=="0") {
				return false;
			}
			return true;
		}

		///<summary>Doesn't delete the old messages, but just the text of the message.  This avoids breaking MessageWasSent().  Only affects messages that are at least four months old, regardless of status.  The hl7msg rows should not be deleted because we do not want the "complete" button to show up again for old appointments.</summary>
		public static void DeleteOldMsgText() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod());
				return;
			}
			string command="UPDATE hl7msg SET MsgText='' "
				+"WHERE DateTStamp < ADDDATE(CURDATE(),INTERVAL -4 MONTH)";
			Db.NonQ(command);
		}

		public static List<HL7Msg> GetOneExisting(HL7Msg hL7Msg) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<HL7Msg>>(MethodBase.GetCurrentMethod(),hL7Msg);
			}
			//Might want to change the following query to:
			//string command="SELECT * FROM hl7msg WHERE HL7Status IN("+POut.Long((int)HL7MessageStatus.InProcessed)+","+POut.Long((int)HL7MessageStatus.OutSent)
			//+") AND MsgText='"+POut.String(hl7Msg.MsgText)+"' "+DbHelper.LimitAnd(1);
			string command="SELECT * FROM hl7msg WHERE MsgText='"+POut.String(hL7Msg.MsgText)+"' "+DbHelper.LimitAnd(1);
			return Crud.HL7MsgCrud.SelectMany(command);//Just 0 or 1 item in list for now.
		}

		public static void UpdateDateTStamp(HL7Msg hL7Msg) {
			if(string.IsNullOrWhiteSpace(hL7Msg.MsgText)) {//don't update DateTStamp if MsgText is blank, that would be all messages more than 4 months old
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),hL7Msg);
				return;
			}
			string command="UPDATE hl7msg SET DateTStamp=CURRENT_TIMESTAMP WHERE MsgText='"+POut.String(hL7Msg.MsgText)+"' ";
			Db.NonQ(command);
		}
	}
}