using CodeBase;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Reflection;
using System.Linq;
using System.Windows.Forms;
using OpenPmsDentalBusiness.Api.PatientsArea;

namespace OpenPmsDentalBusiness{
///<summary></summary>
	public class Referrals{
		#region CachePattern

		private class ReferralCache : CacheListAbs<Referral> {
			protected override List<Referral> GetCacheFromDb() {
				string command="SELECT * FROM referral ORDER BY LName";
				return Crud.ReferralCrud.SelectMany(command);
			}
			protected override List<Referral> TableToList(DataTable table) {
				return Crud.ReferralCrud.TableToList(table);
			}
			protected override Referral Copy(Referral referral) {
				return referral.Copy();
			}
			protected override DataTable ListToTable(List<Referral> listReferrals) {
				return Crud.ReferralCrud.ListToTable(listReferrals,"Referral");
			}
			protected override void FillCacheIfNeeded() {
				Referrals.GetTableFromCache(false);
			}
			protected override bool IsInListShort(Referral referral) {
				return !referral.IsHidden;
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static ReferralCache _referralCache=new ReferralCache();

		public static bool GetExists(Predicate<Referral> match,bool isShort=false) {
			return _referralCache.GetExists(match,isShort);
		}

		public static List<Referral> GetDeepCopy(bool isShort=false) {
			return _referralCache.GetDeepCopy(isShort);
		}

		public static List<Referral> GetWhere(Predicate<Referral> match,bool isShort=false) {
			return _referralCache.GetWhere(match,isShort);
		}

		public static Referral GetFirstOrDefault(Func<Referral,bool> match,bool isShort=false) {
			return _referralCache.GetFirstOrDefault(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_referralCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_referralCache.FillCacheFromTable(table);
				return table;
			}
			return _referralCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_referralCache.ClearCache();
		}
		#endregion

		///<summary>Writes only the columns that differ from referOld, the row as the caller read it. The cached row can be older than the database's,
		///so a whole row is never written.</summary>
		public static void Update(Referral refer,Referral referOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),refer,referOld);
				return;
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				Api.PatientsArea.ReferralSaves.Update(refer,referOld,null,null);
				return;
			}
			Crud.ReferralCrud.Update(refer,referOld);
		}

		///<summary></summary>
		public static long Insert(Referral refer) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				refer.ReferralNum=Meth.GetLong(MethodBase.GetCurrentMethod(),refer);
				return refer.ReferralNum;
			}
			Api.PatientsArea.PatientCalls.CheckDirect("A new referral source");//MA-ROUTE-PAT
			return Crud.ReferralCrud.Insert(refer);
		}

		///<summary></summary>
		public static void Delete(Referral refer) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),refer);
				return;
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT
				Api.PatientsArea.ReferralSaves.Delete(refer);
				return;
			}
			if(RefAttaches.IsReferralAttached(refer.ReferralNum)) {
				throw new ApplicationException(Lans.g("FormReferralEdit","Cannot delete Referral because it is attached to patients"));
			}
			if(Claims.IsReferralAttached(refer.ReferralNum)) {
				throw new ApplicationException(Lans.g("FormReferralEdit","Cannot delete Referral because it is attached to claims"));
			}
			if(Procedures.IsReferralAttached(refer.ReferralNum)) {
				throw new ApplicationException(Lans.g("FormReferralEdit","Cannot delete Referral because it is attached to procedures"));
			}
			string command="DELETE FROM referral "
				+"WHERE ReferralNum = '"+POut.Long(refer.ReferralNum)+"'";
			Db.NonQ(command);
		}

		///<summary>Edit Referral's Delete: the referral, unless something names it (an exception with the program's words), its commlogs, and the Audit Trail line.
		///</summary>
		public static void DeleteWithCommlogs(Referral referral) {
			Meth.NoCheckMiddleTierRole();
			bool isDirect=Api.PatientsArea.PatientCalls.IsDirect();
			Delete(referral);
			if(!isDirect) {
				return;//MA-ROUTE-PAT: the API deleted them with it
			}
			//Referrals.Delete verified there were no attached patients, claims or procedures, so it's safe to delete any attached referral commlogs.
			Commlogs.DeleteForReferral(referral.ReferralNum);
			SecurityLogs.MakeLogEntry(EnumPermType.ReferralEdit,referral.PatNum,"Referral '"+referral.LName+", "+referral.FName+"' deleted");//PatNum should be 0 if not a patient.
		}

		///<summary>Edit Referral's Save. referralOld: as it was loaded, null for a new one. listClinicNums: the clinics it is to have, null to leave them;
		///listClinicNumsOld those it had. listCommlogs: made in the window of a new referral, which get its number. isDuplicateOk: staff said to add one of the same name;
		///funcAskDuplicate asks them when another computer added one since (OpenPMS API only). Surround with try/catch.</summary>
		public static void Save(Referral referral,Referral referralOld,List<long> listClinicNums,List<long> listClinicNumsOld,List<Commlog> listCommlogs,bool isDuplicateOk,
			Func<bool> funcAskDuplicate)
		{
			Meth.NoCheckMiddleTierRole();
			string name="Referral '"+referral.LName+", "+referral.FName+"'";
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT: one save
				if(referralOld==null) {
					Api.PatientsArea.ReferralSaves.Insert(referral,listClinicNums??new List<long>(),listCommlogs.Select(x => x.CommlogNum).ToList(),isDuplicateOk,funcAskDuplicate);
					listCommlogs.ForEach(x => x.ReferralNum=referral.ReferralNum);
				}
				else {
					Api.PatientsArea.ReferralSaves.Update(referral,referralOld,listClinicNums,listClinicNumsOld);
				}
				return;
			}
			if(referralOld==null) {
				SecurityLogs.MakeLogEntry(EnumPermType.ReferralAdd,referral.PatNum,name+" created");
				Insert(referral);
				Signalods.SetInvalid(InvalidType.Referral);//Make sure other instances have the new referral in their cache.
				ReferralClinicLinks.InsertClinicLinksForReferral(referral.ReferralNum,listClinicNums,false);
				//The new referral may have commlog entries, so update all the associated commlogs with the correct ReferralNum.
				for(int i=0;i<listCommlogs.Count;i++) {
					Commlog commlogOld=listCommlogs[i].Copy();
					listCommlogs[i].ReferralNum=referral.ReferralNum;
					Commlogs.Update(listCommlogs[i],commlogOld);
				}
				return;
			}
			SecurityLogs.MakeLogEntry(EnumPermType.ReferralEdit,referral.PatNum,name+" edited");
			Update(referral,referralOld);
			if(listClinicNums!=null) {
				ReferralClinicLinks.InsertClinicLinksForReferral(referral.ReferralNum,listClinicNums,true);
			}
		}

		public static Referral GetFromList(long referralNum) {
			Meth.NoCheckMiddleTierRole();
			return GetFirstOrDefault(x => x.ReferralNum==referralNum);
		}

		///<summary>Includes title like DMD on the end.</summary>
		public static string GetNameLF(long referralNum) {
			Meth.NoCheckMiddleTierRole();
			if(referralNum==0) {
				return "";
			}
			Referral referral=GetFromList(referralNum);
			if(referral==null) {
				return "";
			}
			string retVal=referral.LName;
			if(referral.FName!="") {
				retVal+=", "+referral.FName;
			}
			if(referral.MName!="") {
				retVal+=" "+referral.MName;
			}
			if(referral.Title !="") {
				retVal+=", "+referral.Title;
			}
			//specialty seems to wordy to add here
			return retVal;
		}

		///<summary>Includes title, such as DMD.</summary>
		public static string GetNameFL(long referralNum) {
			Meth.NoCheckMiddleTierRole();
			if(referralNum==0) {
				return "";
			}
			Referral referral=GetFromList(referralNum);
			if(referral==null) {
				return "";
			}
			return referral.GetNameFL();
		}

		///<summary>The referral's primary phone for display: 10-digit values in the office phone format, anything else as stored (25.4,
		///ReferralPhones.GetDisplay).</summary>
		public static string GetPhone(long referralNum) {
			Meth.NoCheckMiddleTierRole();
			Referral referral=GetFirstOrDefault(x => x.ReferralNum==referralNum);
			if(referral!=null) {
				return ReferralPhones.GetDisplay(referral.Telephone);
			}
			return "";
		}

		public static List<Referral> GetAllReferrals() {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Referral>>(MethodBase.GetCurrentMethod());
			}
			string command="SELECT * FROM referral";
			return Crud.ReferralCrud.SelectMany(command);
		}

		///<summary>Returns a list of Referrals with names similar to the supplied string.  Used in dropdown list from referral field in FormPatientAddAll for faster entry.</summary>
		public static List<Referral> GetSimilarNames(string referralLName) {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => x.LName.ToUpper().IndexOf(referralLName.ToUpper())==0);
		}

		///<summary>Used by API. Returns a single Referral with LName exactly matching the supplied string, or null if no match found. </summary>
		public static Referral GetReferralByLName(string LName) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Referral>(MethodBase.GetCurrentMethod(),LName);
			}
			string command="SELECT * FROM referral WHERE LName LIKE '"+POut.String(LName)+"'";//matches regardless of case 
			return Crud.ReferralCrud.SelectOne(command);
		}

		///<summary>Gets Referral info from memory.  Does not make a call to the database unless needed.
		///Returns the true if the referral for the passed in referralNum could be found and sets the out parameter accordingly.
		///Otherwise returns false and referral will be null.</summary>
		[Obsolete("Use GetReferral() and surround with try/catch")]
		public static bool TryGetReferral(long referralNum,out Referral referral) {
			Meth.NoCheckMiddleTierRole();//Uses out parameter.
			referral=null;
			try {
				referral=GetReferral(referralNum);
			}
			catch {}
			return (referral!=null);
		}

		///<summary>Gets Referral info from memory.  Does not make a call to the database unless needed.
		///Returns the first referral matching the referralNum passed in, null if 0 is passed in, or throws an exception if no match found.</summary>
		public static Referral GetReferral(long referralNum) {
			Meth.NoCheckMiddleTierRole();
			if(referralNum==0) {
				return null;
			}
			Referral referral=GetFirstOrDefault(x => x.ReferralNum==referralNum);
			if(referral==null) {
				throw new ApplicationException("Error.  Referral not found: "+referralNum.ToString());
			}
			return referral;
		}

		///<summary>Gets the first referral "from" for the given patient.  Will return null if no "from" found for patient.</summary>
		public static Referral GetReferralForPat(long patNum,List<RefAttach> listRefAttaches=null) {
			Meth.NoCheckMiddleTierRole();
			listRefAttaches=listRefAttaches??RefAttaches.Refresh(patNum);
			for(int i=0;i<listRefAttaches.Count;i++) {
				if(listRefAttaches[i].RefType==ReferralType.RefFrom) {
					Referral referral;
					if(TryGetReferral(listRefAttaches[i].ReferralNum,out referral)) {
						return referral;
					}
				}
			}
			return null;
		}

		///<summary>Gets a referral from the database.</summary>
		public static Referral GetReferralForApi(long referralNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<Referral>(MethodBase.GetCurrentMethod(),referralNum);
			}
			string command="SELECT * FROM referral WHERE ReferralNum='"+POut.Long(referralNum)+"'";
			return Crud.ReferralCrud.SelectOne(command);
		}

		///<summary>Gets all Referrals from the database. Returns empty list if not found.</summary>
		public static List<Referral> GetReferralsForApi(int limit,int offset,bool isHidden,bool notPerson,bool isDoctor,bool isPreferred,bool isPatient) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<Referral>>(MethodBase.GetCurrentMethod(),limit,offset,isHidden,notPerson,isDoctor,isPreferred,isPatient);
			}
			string command="SELECT * FROM referral WHERE TRUE ";//so the rest can be AND. No date: a row of an earlier version can hold a zero date, which is before 0001-01-01
			if(isHidden) {
				command+="AND IsHidden=1 ";
			}
			if(notPerson) {
				command+="AND NotPerson=1 ";
			}
			if(isDoctor) {
				command+="AND IsDoctor=1 ";
			}
			if(isPreferred) {
				command+="AND IsPreferred=1 ";
			}
			if(isPatient) {
				command+="AND PatNum>0 ";
			}
			command+="ORDER BY referralNum "//same fixed order each time
				+"LIMIT "+POut.Int(offset)+", "+POut.Int(limit);
			return Crud.ReferralCrud.SelectMany(command);
		}
		///<summary>Gets IsDoctors referred "from" referrals for the given patient.  Will return empty list if no "from" and IsDoctor found for patient.</summary>
		public static List<Referral> GetIsDoctorReferralsForPat(long patNum,List<RefAttach> listRefAttaches=null) {
			Meth.NoCheckMiddleTierRole();
			List<Referral> retVal=new List<Referral>();
			listRefAttaches=listRefAttaches??RefAttaches.Refresh(patNum);
			for(int i=0;i<listRefAttaches.Count;i++) {
				if(listRefAttaches[i].RefType==ReferralType.RefFrom) {
					Referral referral;
					if(TryGetReferral(listRefAttaches[i].ReferralNum,out referral) && referral.IsDoctor) {
						retVal.Add(referral);
					}
				}
			}
			return retVal;
		}

		///<summary>Replaces all patient's referral "From" and "IsDoctor" fields in the given message.  Returns the resulting string.
		///Replaces: [ReferredFromProvInitialReferralNum], [ReferredFromProvInitialNameF],etc.</summary>
		public static string ReplaceRefProvider(string message,Patient pat,EmailType emailType=EmailType.Regular,bool isLast=true,MessageFacts messageFacts=null) {
			if(pat==null) {
				return message;
			}
			if(!message.Contains("[ReferredFromProv")) {//Only ask when a tag is used.
				return ReplaceTags.Finish(message,isLast);
			}
			List<Referral> listRefFrom=messageFacts!=null ? messageFacts.ListReferralsFrom.FindAll(x => x.IsDoctor)
				: Referrals.GetIsDoctorReferralsForPat(pat.PatNum,Api.ProgramLinks.BridgeReads.GetRefAttaches(pat.PatNum));
			string retVal=message;
			//The oldest referral 'From". Without one nothing stands in the places of its tags: the tags themselves went to the patient.
			Referral refOldest=listRefFrom.FirstOrDefault()??new Referral();
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvInitialReferralNum]",(refOldest.ReferralNum==0 ? "" : refOldest.ReferralNum.ToString()),emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvInitialNameF]",refOldest.FName??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvInitialNameL]",refOldest.LName??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvInitialPhone]",refOldest.Telephone??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvInitialAddress]",refOldest.Address??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvInitialAddress2]",refOldest.Address2??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvInitialCity]",refOldest.City??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvInitialState]",refOldest.ST??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvInitialZip]",refOldest.Zip??"",emailType);
			//The most recent referral "From".
			Referral refNewest=listRefFrom.LastOrDefault()??new Referral();
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvMostRecentReferralNum]",(refNewest.ReferralNum==0 ? "" : refNewest.ReferralNum.ToString()),emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvMostRecentNameF]",refNewest.FName??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvMostRecentNameL]",refNewest.LName??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvMostRecentPhone]",refNewest.Telephone??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvMostRecentAddress]",refNewest.Address??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvMostRecentAddress2]",refNewest.Address2??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvMostRecentCity]",refNewest.City??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvMostRecentState]",refNewest.ST??"",emailType);
			retVal=ReplaceTags.ReplaceExactTag(retVal,"[ReferredFromProvMostRecentZip]",refNewest.Zip??"",emailType);
			return ReplaceTags.Finish(retVal,isLast);
		}

		///<summary>Gets all referrals by RefNum.  Returns an empty list if no matches.</summary>
		public static List<Referral> GetReferrals(List<long> listRefNums) {
			Meth.NoCheckMiddleTierRole();
			return GetWhere(x => listRefNums.Contains(x.ReferralNum));
		}

		///<summary>Gets the referral information string that is displayed on the Patient Edit window. Returns a 'Result' object. Pass in textbox if you want this method to 
		///abbreviate the generated string so that it fits within certain bounds. If there was an error generating the string, returns the result object with the 'IsSuccess' flag 
		///set to false, and possibly with an error message as well. If successful, then we return the result object with the 'IsSuccess' flag set to true, and with the 
		///full string in Result.Msg and the abbreviated string in Result.Msg2.</summary>
		public static Result GetReferralText(long patNum,TextBox textBox=null) {
			return GetReferralText(RefAttaches.Refresh(patNum),textBox);
		}

		///<summary>listRefAttaches: all of the patient's, in their order.</summary>
		public static Result GetReferralText(List<RefAttach> listRefAttaches,TextBox textBox) {
			Result result=new Result() { IsSuccess=false };
			string firstRefNameTypeAbbr="";
			string firstRefType="";
			string firstRefFullName="";
			RefAttach refAttach=listRefAttaches.FirstOrDefault(x => x.RefType==ReferralType.RefFrom);
			if(refAttach==null) {
				return result;
			}
			Referral referral=null;
			try{
				referral=GetReferral(refAttach.ReferralNum);
			}
			catch(ApplicationException appEx){ 
				result.Msg=Lans.g("Referrals","Could not retrieve referral. Please run Database Maintenance or call support.");
				return result;	
			}
			firstRefFullName=GetNameLF(referral.ReferralNum);
			if(referral.PatNum>0) {
				firstRefType=" (patient)";
			}
			else if(referral.IsDoctor) {
				firstRefType=" (doctor)";
			}
			string suffix="";
			if(listRefAttaches.Count(x => x.RefType==ReferralType.RefFrom)>1) {
				suffix=" (+"+(listRefAttaches.Count(x => x.RefType==ReferralType.RefFrom)-1)+" more)";
			}
			if(textBox!=null) {
				firstRefNameTypeAbbr=firstRefFullName;
				for(int i=1;i<firstRefFullName.Length+1;i++) {//i is used as the length to substring, not an index, so i<firstRefName.Length+1 is safe
					if(TextRenderer.MeasureText(firstRefFullName.Substring(0,i)+firstRefType+suffix,textBox.Font).Width<textBox.Width)	{
						continue;
					}
					firstRefNameTypeAbbr=firstRefFullName.Substring(0,i-1);
					break;
				}
				firstRefNameTypeAbbr+=firstRefType+suffix;//both firstRefType and suffix could be blank, but they will show regardless of the length of firstRefName
				//Example: Schmidt, John Jacob Jingleheimer, DDS (doctor) (+5 more) 
				//might be shortened to : Schmidt, John Jaco (doctor) (+5 more) 
			}
			else {
				firstRefNameTypeAbbr=firstRefFullName+firstRefType+suffix;
			}
			result.IsSuccess=true;
			result.Msg=firstRefFullName+firstRefType+suffix;//Full string
			result.Msg2=firstRefNameTypeAbbr;//Possibly abbreviated string
			return result;
		}

		///<summary>Merges two referrals into a single referral. Returns false if both referrals are the same.</summary>
		public static bool MergeReferrals(long refNumInto,long refNumFrom) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),refNumInto,refNumFrom);
			}
			if(refNumInto==refNumFrom) {
				//Do not merge the same referral onto itself.
				return false;
			}
			if(Api.PatientsArea.PatientCalls.IsRouted()) {//MA-ROUTE-PAT: claims, procedures, commlogs and attachments, with the line in the Audit Trail
				Api.PatientsArea.ReferralSaves.Merge(refNumInto,refNumFrom);
				return true;
			}
			Api.TasksArea.TaskCalls.CheckDirect("Referrals.MergeReferrals");//MA-ROUTE-TASKS: commlog.ReferralNum below
			string command;
			//CLAIMS-MOVE-9 (G8): with the claims area served, claim.ReferringProv through reassignClaimReferences (Referral). CLAIMS-MOVE-12 (F2): first
			//(the Referral kind reads none of the rows below), so a failure (ApplicationException in the API's words) stops the merge with nothing written.
			bool isClaimsAreaServed=ClaimsOutsideRouted.IsServedNow();
			if(isClaimsAreaServed) {
				ClaimsOutsideRouted.ReassignReferencesFirst(Api.ApiClaims.ReferenceKindReferral,refNumFrom,refNumInto);
			}
			if(!isClaimsAreaServed) {
				command="UPDATE claim "
					+"SET ReferringProv="+POut.Long(refNumInto)+" "
					+"WHERE ReferringProv="+POut.Long(refNumFrom);
				Db.NonQ(command);
				command="UPDATE claim "
					+"SET OrderingReferralNum="+POut.Long(refNumInto)+" "
					+"WHERE OrderingReferralNum="+POut.Long(refNumFrom);
				Db.NonQ(command);
			}
			command="UPDATE procedurelog "
				+"SET OrderingReferralNum="+POut.Long(refNumInto)+" "
				+"WHERE OrderingReferralNum="+POut.Long(refNumFrom);
			Db.NonQ(command);
			command="UPDATE commlog "
				+"SET ReferralNum="+POut.Long(refNumInto)+" "
				+"WHERE ReferralNum="+POut.Long(refNumFrom);
			Db.NonQ(command);
			command="UPDATE refattach "
				+"SET ReferralNum="+POut.Long(refNumInto)+" "
				+"WHERE ReferralNum="+POut.Long(refNumFrom);
			Db.NonQ(command);
			command="DELETE FROM referralcliniclink "
				+"WHERE ReferralNum="+POut.Long(refNumFrom);
			Db.NonQ(command);
			Crud.ReferralCrud.Delete(refNumFrom);
			return true;
		}

		///<summary>Returns how many patients this referral is attached to. A patient who was referred twice counts once.</summary>
		public static int CountReferralAttach(long referralNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetInt(MethodBase.GetCurrentMethod(),referralNum);
			}
			if(Api.ApiRouting.IsReadRouted(Api.ApiArea.Patients)) {//READS-SETUP
				return RecordUseReads.Count("Referral",referralNum,"Patients");
			}
			string command="SELECT COUNT(DISTINCT PatNum) FROM refattach "
				+"WHERE ReferralNum="+POut.Long(referralNum);
			return PIn.Int(Db.GetCount(command));
		}

		///<summary>Used to check if a specialty is in use when user is trying to hide it.</summary>
		public static bool IsSpecialtyInUse(long defNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetBool(MethodBase.GetCurrentMethod(),defNum);
			}
			return _referralCache.GetRowsNow().Exists(x => x.Specialty==defNum);
		}

		///<summary>What a referral that is a patient takes from the patient's chart, shortened as the database always stored it: the referral's columns are narrower.</summary>
		public static void FitFromPatient(Referral referral) {
			Meth.NoCheckMiddleTierRole();
			referral.ST=TextFit.Start(referral.ST,ColumnWidths.Get<Referral>(nameof(Referral.ST)));
			referral.Zip=TextFit.Start(referral.Zip,ColumnWidths.Get<Referral>(nameof(Referral.Zip)));
			referral.SSN=TextFit.Start(GetSsnToStore(referral.SSN),ColumnWidths.Get<Referral>(nameof(Referral.SSN)));
			referral.Phone2=TextFit.Start(referral.Phone2,ColumnWidths.Get<Referral>(nameof(Referral.Phone2)));
		}

		///<summary>An SSN or tax number without what was typed between its digits (123-45-6789, 12-3456789, 123.45.6789): exactly nine digits are left, which is what the column holds. Anything else as it was typed.
		///</summary>
		public static string GetSsnToStore(string ssn) {
			Meth.NoCheckMiddleTierRole();
			string digits=new string((ssn??"").Where(char.IsAsciiDigit).ToArray());
			return digits.Length==9 ? digits : (ssn??"").Trim();
		}

		///<summary>When importing referrals from forms, we attach them to a referral with LName=Other and FName empty. This single referral gets reused by any import. This method gets that referral, inserting it if it does not yet exist.</summary>
		public static Referral GetOther(){
			Referral referral=Referrals.GetFirstOrDefault(x=>x.LName=="Other" && x.FName=="");
			if(referral!=null){
				return referral;
			}
			referral=new Referral();
			referral.LName="Other";
			Insert(referral);
			Signalods.SetInvalid(InvalidType.Referral);
			List<long> listClinicNums=Clinics.GetDeepCopy().Select(x=>x.ClinicNum).ToList();
			ReferralClinicLinks.InsertClinicLinksForReferral(referral.ReferralNum,listClinicNums,false);
			RefreshCache();
			return referral;
		}
	}
}