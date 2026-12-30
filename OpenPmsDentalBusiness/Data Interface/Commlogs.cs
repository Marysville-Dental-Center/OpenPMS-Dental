using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Linq;
using System.Reflection;
using CodeBase;
using DataConnectionBase;
using OpenPmsDentalBusiness.Api.TasksArea;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class Commlogs {
		#region Get Methods

		///<summary>Returns the list of CommItemTypeAutos. Filters out the IsODHQ-only CommItemTypeAuto when the user is not in HQ.</summary>
		public static List<CommItemTypeAuto> GetCommItemTypes() {
			Meth.NoCheckMiddleTierRole();
			List<CommItemTypeAuto> listCommonItemTypeAutos=Enum.GetValues(typeof(CommItemTypeAuto)).Cast<CommItemTypeAuto>().ToList();
			listCommonItemTypeAutos.RemoveAll(x => GenericTools.IsODHQ(x)); //remove the HQ-only commlog type(s)
			return listCommonItemTypeAutos;
		}

		#endregion

		#region Misc Methods
		///<summary>Returns true if there are any rows that have a Note with char length greater than 65,535</summary>
		public static bool HasAnyLongNotes() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod());
			}
			string command="SELECT COUNT(*) FROM commlog WHERE CHAR_LENGTH(commlog.Note)>65535";
			return (Db.GetCount(command)!="0");
		}

		///<summary>Tailored for OD HQ.  Gets the most recent commlog.CommDateTime for a given patNum of type "support call or chat".
		///Returns DateTime.MinValue if no entry found.</summary>
		public static DateTime GetDateTimeOfLastEntryForPat(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<DateTime>(MethodBase.GetCurrentMethod(),patNum);
			}
			//no need for Oracle compatibility
			string command="SELECT CommDateTime "
				+"FROM commlog "
				+"WHERE PatNum="+POut.Long(patNum)+" "
				+"AND (CommType=292 OR CommType=441) "//support call or chat, DefNums
				+"AND CommSource="+POut.Int((int)CommItemSource.User)+" "
				+"ORDER BY CommDateTime DESC "
				+"LIMIT 1";
			return PIn.DateT(Db.GetScalar(command));
		}

		///<summary>Gets all referral specific commlogs. If referralNum is 0, returns empty list.</summary>
		public static List<Commlog> GetForReferral(long referralNum) {
			if(referralNum==0) {//Don't bother going and looking for every commlog where referralNum=0.
				return new List<Commlog>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Commlog>>(MethodBase.GetCurrentMethod(),referralNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Patients)) {//READS-SETUP
				return Api.Rows.ApiRows.List(new Api.Rows.CommlogFilter { ReferralNum=referralNum }).OrderBy(x => x.CommDateTime).ToList();
			}
			string command="SELECT * "
				+"FROM commlog "
				+"WHERE ReferralNum="+POut.Long(referralNum)+" "
				+"ORDER BY CommDateTime";
			return Crud.CommlogCrud.SelectMany(command);
		}

		///<summary>Deletes all commlogs associated to the referral passed in.</summary>
		public static void DeleteForReferral(long referralNum) {
			if(referralNum==0) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),referralNum);
				return;
			}
			if(TaskCalls.IsRouted()) {//MA-ROUTE-TASKS
				GetForReferral(referralNum).ForEach(x => CommlogSaves.Delete(x.CommlogNum));
				return;
			}
			string command="DELETE FROM commlog WHERE ReferralNum="+POut.Long(referralNum);
			Db.NonQ(command);
		}
		#endregion

		///<summary>Gets all items for the current patient ordered by date.</summary>
		public static List<Commlog> Refresh(long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Commlog>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command=
				"SELECT * FROM commlog"
				+" WHERE PatNum = '"+POut.Long(patNum)+"'"
				+" ORDER BY CommDateTime";
			return Crud.CommlogCrud.SelectMany(command);
		}

		///<summary>Gets one commlog item from database.</summary>
		public static Commlog GetOne(long commlogNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Commlog>(MethodBase.GetCurrentMethod(),commlogNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.TasksCommlog)) {//READS-TASKS
				return Api.Rows.ApiRows.Get<Commlog>(commlogNum);
			}
			return Crud.CommlogCrud.SelectOne(commlogNum);
		}

		///<summary>If a commlog exists with today's date for the current user and has no stop time, then that commlog is returned so it can be reopened.  Otherwise, return null.</summary>
		public static Commlog GetIncompleteEntry(long userNum,long patNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Commlog>(MethodBase.GetCurrentMethod(),userNum,patNum);
			}
			//no need for Oracle compatibility
			string command="SELECT * FROM commlog WHERE DATE(CommDateTime)=CURDATE() "
				+"AND UserNum="+POut.Long(userNum)+" "
				+"AND PatNum="+POut.Long(patNum)+" "
				+"AND (CommType=292 OR CommType=441) "//support call or chat, DefNums
				+"AND Mode_="+POut.Int((int)CommItemMode.Phone)+" "//mode=phone
				+"AND DateTimeEnd < '1880-01-01' LIMIT 1";
			return Crud.CommlogCrud.SelectOne(command);
		}

		///<summary>Direct writes only, for tools and tests: the program says what records the entry, with the other one.</summary>
		public static long Insert(Commlog commlog) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				commlog.CommlogNum=Meth.GetLong(MethodBase.GetCurrentMethod(),commlog);
				return commlog.CommlogNum;
			}
			TaskCalls.CheckDirect("Commlogs.Insert");
			commlog.Note=TypedNotes.OfCommlog(commlog.Note,null,commlog.PatNum);
			return InsertRow(commlog);
		}

		private static long InsertRow(Commlog commlog) {
			return Crud.CommlogCrud.Insert(commlog);
		}

		///<summary>commlogOrigin: what records it. Through the OpenPMS API it decides the permission and the line in the security log, which the API writes; the author is then
		///the signed-in user. The Commlog window saves with a CommlogWindowSave there.</summary>
		public static long Insert(Commlog commlog,CommlogOrigin commlogOrigin) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				commlog.CommlogNum=Meth.GetLong(MethodBase.GetCurrentMethod(),commlog,commlogOrigin);
				return commlog.CommlogNum;
			}
			if(TaskCalls.IsRouted()) {//MA-ROUTE-TASKS
				CommlogSaves.InsertMany(commlog,new List<Commlog> { commlog },commlogOrigin);
				return commlog.CommlogNum;
			}
			if(commlogOrigin==CommlogOrigin.TextMessage) {//what was sent, as it was sent
				return InsertRow(commlog);
			}
			return Insert(commlog);
		}

		///<summary>Several entries of one action, in one call through the OpenPMS API.</summary>
		public static void InsertMany(List<Commlog> listCommlogs,CommlogOrigin commlogOrigin) {
			Meth.NoCheckMiddleTierRole();
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS
				CommlogSaves.InsertMany(listCommlogs,listCommlogs,commlogOrigin);
				return;
			}
			for(int i=0;i<listCommlogs.Count;i++) {
				Insert(listCommlogs[i],commlogOrigin);
			}
		}

		///<summary></summary>
		public static void Update(Commlog commlog) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),commlog);
				return;
			}
			if(TaskCalls.IsRouted()) {//MA-ROUTE-TASKS
				CommlogSaves.Update(commlog,null);
				return;
			}
			commlog.Note=TypedNotes.OfCommlog(commlog.Note,() => GetOne(commlog.CommlogNum)?.Note,commlog.PatNum);
			Crud.CommlogCrud.Update(commlog);
		}

		///<summary>Updates only the changed fields (if any).</summary>
		public static bool Update(Commlog commlog,Commlog commlogOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),commlog,commlogOld);
			}
			if(TaskCalls.IsRouted()) {//MA-ROUTE-TASKS
				if(TaskCalls.IsSame(commlog,commlogOld)) {
					return false;
				}
				CommlogSaves.Update(commlog,commlogOld);
				return true;
			}
			commlog.Note=TypedNotes.OfCommlog(commlog.Note,() => commlogOld.Note,commlog.PatNum);
			return Crud.CommlogCrud.Update(commlog,commlogOld);
		}

		///<summary></summary>
		public static void Delete(Commlog commlog) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),commlog);
				return;
			}
			if(TaskCalls.IsRouted()) {//MA-ROUTE-TASKS
				CommlogSaves.Delete(commlog.CommlogNum);
				return;
			}
			string command="SELECT COUNT(*) FROM smsfrommobile WHERE CommlogNum="+POut.Long(commlog.CommlogNum);
			if(Db.GetCount(command)!="0") {
				throw new Exception(Lans.g("CommLogs","Not allowed to delete a commlog attached to a text message."));
			}
			Crud.CommlogCrud.Delete(commlog.CommlogNum);
		}

		///<summary>The same entry for another patient (the recall list's Commlog button with several patients selected). It is not signed: the signature was
		///made for the first patient's entry, and would stay valid on the others, since its key does not hold the patient.</summary>
		public static Commlog GetCopyForPatient(Commlog commlog,long patNum) {
			Meth.NoCheckMiddleTierRole();
			Commlog commlogCopy=commlog.Copy();
			commlogCopy.CommlogNum=0;
			commlogCopy.IsNew=true;
			commlogCopy.PatNum=patNum;
			commlogCopy.Signature="";
			commlogCopy.SigIsTopaz=false;
			return commlogCopy;
		}

		///<summary>Used when printing or emailing recall to make a commlog entry without any display.</summary>
		public static void InsertForRecallOrReactivation(long patNum,CommItemMode commItemMode,int numberOfReminders,long defNumNewStatus,CommItemTypeAuto commonItemTypeAuto=CommItemTypeAuto.RECALL) {
			Meth.NoCheckMiddleTierRole();
			InsertForRecallOrReactivation(patNum,commItemMode,numberOfReminders,defNumNewStatus,CommItemSource.User,Security.CurUser.UserNum//Recall commlog not associated to the Web Sched app.
				,DateTime.Now,commonItemTypeAuto);
		}

		///<summary>Used when printing or emailing recall to make a commlog entry without any display.  
		///Set commSource to the corresponding entity that is making this recall.  E.g. Web Sched.
		///If the commSource is a 3rd party, set it to ProgramLink and make an overload that accepts the ProgramNum.</summary>
		public static Commlog InsertForRecallOrReactivation(long patNum,CommItemMode commItemMode,int numberOfReminders,long defNumNewStatus,CommItemSource commItemSource,long userNum,DateTime dateTimeNow,CommItemTypeAuto commItemTypeAuto=CommItemTypeAuto.RECALL,string message="") 
		{
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Commlog>(MethodBase.GetCurrentMethod(),patNum,commItemMode,numberOfReminders,defNumNewStatus,commItemSource,userNum,
					dateTimeNow,commItemTypeAuto,message);
			}
			TaskCalls.CheckDirect("Commlogs.InsertForRecallOrReactivation");//MA-ROUTE-TASKS: InsertForRecallsOrReactivations
			long commType=Commlogs.GetTypeAuto(commItemTypeAuto);
			Commlog commlog=GetTodayCommlog(patNum,commItemMode,commItemTypeAuto);
			if(commlog!=null) {
				return commlog;
			}
			commlog=new Commlog();
			commlog.PatNum=patNum;
			commlog.CommDateTime=dateTimeNow;
			commlog.CommType=commType;
			commlog.Mode_=commItemMode;
			commlog.SentOrReceived=CommSentOrReceived.Sent;
			commlog.Note=GetRecallNote(numberOfReminders,defNumNewStatus,commItemTypeAuto,message);
			commlog.UserNum=userNum;
			commlog.CommSource=commItemSource;
			commlog.CommlogNum=Insert(commlog);
			EhrMeasureEvent ehrMeasureEventNew=new EhrMeasureEvent();
			ehrMeasureEventNew.DateTEvent=commlog.CommDateTime;
			ehrMeasureEventNew.EventType=EhrMeasureEventType.ReminderSent;
			ehrMeasureEventNew.PatNum=commlog.PatNum;
			string moreInfo=commlog.Note;
			if(moreInfo.Length>200) {
				moreInfo=moreInfo.Substring(0,199)+"...";
			}
			ehrMeasureEventNew.MoreInfo=moreInfo;
			EhrMeasureEvents.Insert(ehrMeasureEventNew);
			return commlog;
		}

		///<summary>MA-ROUTE-TASKS: the same for all patients of a list, through the OpenPMS API: one a day for each patient and way, with the reminder of the EHR measures.</summary>
		public static void InsertForRecallsOrReactivations(List<(long patNum,int numberOfReminders)> listReminders,CommItemMode commItemMode,long defNumNewStatus,
			CommItemTypeAuto commItemTypeAuto)
		{
			Meth.NoCheckMiddleTierRole();
			List<Commlog> listCommlogs=listReminders.Select(x => new Commlog { PatNum=x.patNum,Mode_=commItemMode,SentOrReceived=CommSentOrReceived.Sent,
				Note=GetRecallNote(x.numberOfReminders,defNumNewStatus,commItemTypeAuto) }).ToList();
			CommlogSaves.InsertMany(listReminders,listCommlogs,commItemTypeAuto==CommItemTypeAuto.RECALL ? CommlogOrigin.RecallList : CommlogOrigin.ReactivationList);
		}

		private static string GetRecallNote(int numberOfReminders,long defNumNewStatus,CommItemTypeAuto commItemTypeAuto,string message="") {
			Meth.NoCheckMiddleTierRole();
			string commTypeStr="Reactivation";
			if(commItemTypeAuto==CommItemTypeAuto.RECALL){
				commTypeStr="Recall";
			}
			string note;
			if(numberOfReminders==0){
				note=Lans.g("FormRecallList",$"{commTypeStr} reminder.");
			}
			else if(numberOfReminders==1) {
				note=Lans.g("FormRecallList",$"Second {commTypeStr} reminder.");
			}
			else if(numberOfReminders==2) {
				note=Lans.g("FormRecallList",$"Third {commTypeStr} reminder.");
			}
			else {
				note=Lans.g("FormRecallList",$"{commTypeStr} reminder:")+" "+(numberOfReminders+1).ToString();
			}
			if(defNumNewStatus==0) {
				note+="  "+Lans.g("Commlogs","Status None");
			}
			else {
				note+="  "+Defs.GetName(DefCat.RecallUnschedStatus,defNumNewStatus);
			}
			if(!string.IsNullOrWhiteSpace(message)) {
				note+="\r\n"+message;
			}
			return note;
		}

		///<summary>Gets an existing Commlog sent today for patNum, _mode, and type.  Returns null if not found or no defs are setup for type.</summary>
		public static Commlog GetTodayCommlog(long patNum,CommItemMode commItemMode,CommItemTypeAuto commItemTypeAuto) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Commlog>(MethodBase.GetCurrentMethod(),patNum,commItemMode,commItemTypeAuto);
			}
			long commType=Commlogs.GetTypeAuto(commItemTypeAuto);
			string command;
			string dateSQL="CURDATE()";
			if(ODBuild.IsUnitTest) {
				dateSQL=POut.Date(DateTime_.Today,true);
			}
			if(commType==0) {
				return null;
			}
			command="SELECT * FROM commlog WHERE ";
			command+=DbHelper.DtimeToDate("CommDateTime")+" = "+dateSQL;
			command+=" AND PatNum="+POut.Long(patNum)+" AND CommType="+POut.Long(commType)
				+" AND Mode_="+POut.Long((int)commItemMode)
				+" AND SentOrReceived=1";
			List<Commlog> listCommlogs=Crud.CommlogCrud.SelectMany(command).OrderByDescending(x => x.CommDateTime).ToList();
			return listCommlogs.FirstOrDefault();
		}

		///<Summary>Returns a defnum.  If no match, then it returns the first one in the list in that category.
		///If there are no defs in the category, 0 is returned.</Summary>
		public static long GetTypeAuto(CommItemTypeAuto commItemTypeAuto) {
			Meth.NoCheckMiddleTierRole();
			List<Def> listDefs=Defs.GetDefsForCategory(DefCat.CommLogTypes);
			Def def=listDefs.Find(x => x.ItemValue==commItemTypeAuto.ToString());
			if(def!=null) {
				return def.DefNum;
			}
			if(listDefs.Count > 0) {
				return listDefs[0].DefNum;
			}
			return 0;
		}

		public static int GetRecallUndoCount(DateTime date) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),date);
			}
			string command="SELECT COUNT(*) FROM commlog "
				+"WHERE "+DbHelper.DtimeToDate("CommDateTime")+" = "+POut.Date(date)+" "
				+"AND (SELECT ItemValue FROM definition WHERE definition.DefNum=commlog.CommType) ='"+CommItemTypeAuto.RECALL.ToString()+"'";
			return PIn.Int(Db.GetScalar(command));
		}

		///<summary>Recall list undo, with its line in the security log. count: how many the user was shown.</summary>
		public static void RecallUndo(DateTime date,int count) {
			Meth.NoCheckMiddleTierRole();
			if(TaskCalls.IsOn()) {//MA-ROUTE-TASKS
				CommlogSaves.UndoRecall(date,count);
				return;
			}
			RecallUndoDirect(date);
			SecurityLogs.MakeLogEntry(EnumPermType.CommlogEdit,0,"Recall list undo tool ran");
		}

		///<summary>Without the line in the security log: RecallUndo.</summary>
		public static void RecallUndoDirect(DateTime date) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),date);
				return;
			}
			TaskCalls.CheckDirect("Commlogs.RecallUndoDirect");
			string command="DELETE FROM commlog "
				+"WHERE "+DbHelper.DtimeToDate("CommDateTime")+" = "+POut.Date(date)+" "
				+"AND (SELECT ItemValue FROM definition WHERE definition.DefNum=commlog.CommType) ='"+CommItemTypeAuto.RECALL.ToString()+"'";
			Db.NonQ(command);
		}

		///<summary>Returns the message used to ask if the user would like to save the appointment/patient note as a commlog when deleting an appointment/patient note.  Only returns up to the first 30 characters of the note.</summary>
		public static string GetDeleteApptCommlogMessage(string noteText,ApptStatus apptStatus) {
			Meth.NoCheckMiddleTierRole();
			string commlogMsgText="";
			if(noteText=="") {
				return commlogMsgText;
			}
			if(apptStatus==ApptStatus.PtNote || apptStatus==ApptStatus.PtNoteCompleted){
				commlogMsgText=Lans.g("Commlogs","Save patient note in CommLog?")+"\r\n"+"\r\n";
			}
			else{
				commlogMsgText=Lans.g("Commlogs","Save appointment note in CommLog?")+"\r\n"+"\r\n";
			}
			//Show up to 30 characters of the note because they can get rather large thus pushing the buttons off the screen.
			commlogMsgText+=noteText.Substring(0,Math.Min(noteText.Length,30));
			if(noteText.Length>30){//Append ... to the end of the message so that they know there is more to the note than what is displayed.
				commlogMsgText+="...";
			}
			return commlogMsgText;
		}

		/// <summary>Returns up to the first 30 characters of the note that will be saved into a new Commlog.</summary>
		public static string GetCommlogMessageText(string noteText) {
			Meth.NoCheckMiddleTierRole();
			string commlogMsgText="";
			commlogMsgText+=noteText.Substring(0,Math.Min(noteText.Length,30));
			if(noteText.Length>30){//Append ... to the end of the message so that they know there is more to the note than what is displayed.
				commlogMsgText+="...";
			}
			return commlogMsgText;
		}

		///<summary>Gets all commlogs for family that contain a DateTimeEnd entry.  Used internally to keep track of how long calls lasted.</summary>
		public static List<Commlog> GetTimedCommlogsForPat(long guarantor) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Commlog>>(MethodBase.GetCurrentMethod(),guarantor);
			}
			string command="SELECT commlog.* FROM commlog "
				+"INNER JOIN patient ON commlog.PatNum=patient.PatNum AND patient.Guarantor="+POut.Long(guarantor)+" "
				+"WHERE "+DbHelper.Year("commlog.DateTimeEnd")+">1";
			return Crud.CommlogCrud.SelectMany(command);
		}

		///<summary>This returns whether the commlog is an automated type that should be shortened in display.</summary>
		public static bool IsAutomated(string commType,CommItemSource commItemSource) {
			Meth.NoCheckMiddleTierRole();
			CommItemTypeAuto commItemTypeAuto;
			try{
				commItemTypeAuto=(CommItemTypeAuto)Enum.Parse(typeof(CommItemTypeAuto),commType,ignoreCase:true);
			}
			catch{
				return false;
			}
			bool isAutomated=commItemSource!=CommItemSource.User || commItemTypeAuto==CommItemTypeAuto.FHIR;
			return isAutomated;
		}

		///<summary>Returns the first line in a note, trimmed to 38 characters if there is no newline.</summary>
		public static string GetNoteFirstLine(string value) {
			Meth.NoCheckMiddleTierRole();
			int index=value.IndexOf(Environment.NewLine);
			if(index!=-1 && index<=38) {//If there is a newline within bounds
				//Trim at the newline.
				return value.Substring(0,index) + "(...)";
			}
			if(value.Length>38) {
				return value.Substring(0,38) + "(...)";
			}
			return value;
		}
	}

	///<summary>What records a commlog entry, by the names the OpenPMS API has for it (createCommlogs).</summary>
	public enum CommlogOrigin {
		///<summary>The Commlog window, by Save.</summary>
		Window,
		///<summary>The Commlog window, by itself.</summary>
		Autosave,
		RecallList,
		ReactivationList,
		TextMessage,
		Appointment,
		Postcard,
		Letter,
		DiscountPlan,
		RepeatingCharge,
		///<summary>What another program's file held.</summary>
		Import,
		///<summary>A referral source's entry.</summary>
		Referral,
	}

	///<summary></summary>
	public enum CommItemTypeAuto {
		///<summary>0</summary>
		[ShortDescription("APPT"),Description("Appointent")]
		APPT,
		///<summary>1</summary>
		[ShortDescription("FIN"),Description("Financial")]
		FIN,
		///<summary>2</summary>
		[ShortDescription("RECALL"),Description("Recall")]
		RECALL,
		///<summary>3</summary>
		[ShortDescription("MISC"),Description("Miscellaneous")]
		MISC,
		///<summary>4</summary>
		[ShortDescription("TEXT"),Description("Text Communication (E-mail, Sms, etc.)")]
		TEXT,
		///<summary>5</summary>
		[ShortDescription("ODHQ"),Description("Open Dental HQ-Generated"),IsODHQ]
		ODHQ,
		///<summary>6</summary>
		[ShortDescription("REACT"),Description("Reactivation")]
		REACT,
		///<summary>6</summary>
		[ShortDescription("FHIR"),Description("FHIR API")]
		FHIR,
	}

}

















