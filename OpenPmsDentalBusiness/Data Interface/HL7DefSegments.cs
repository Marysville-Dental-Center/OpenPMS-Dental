using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Reflection;
using System.Text;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class HL7DefSegments{
		#region CachePattern

		private class HL7DefSegmentCache : CacheListAbs<HL7DefSegment> {
			protected override List<HL7DefSegment> GetCacheFromDb() {
				string command="SELECT * FROM hl7defsegment ORDER BY ItemOrder";
				return Crud.HL7DefSegmentCrud.SelectMany(command);
			}
			protected override List<HL7DefSegment> TableToList(DataTable table) {
				return Crud.HL7DefSegmentCrud.TableToList(table);
			}
			protected override HL7DefSegment Copy(HL7DefSegment HL7DefSegment) {
				return HL7DefSegment.Clone();
			}
			protected override DataTable ListToTable(List<HL7DefSegment> listHL7DefSegments) {
				return Crud.HL7DefSegmentCrud.ListToTable(listHL7DefSegments,"HL7DefSegment");
			}
			protected override void FillCacheIfNeeded() {
				HL7DefSegments.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static HL7DefSegmentCache _HL7DefSegmentCache=new HL7DefSegmentCache();

		public static List<HL7DefSegment> GetDeepCopy(bool isShort=false) {
			return _HL7DefSegmentCache.GetDeepCopy(isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_HL7DefSegmentCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_HL7DefSegmentCache.FillCacheFromTable(table);
				return table;
			}
			return _HL7DefSegmentCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_HL7DefSegmentCache.ClearCache();
		}
		#endregion

		///<summary>The segments of these messages as they are now, in their order. No child objects included.</summary>
		public static List<HL7DefSegment> GetShallowFromDb(List<long> listHL7DefMessageNums) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<HL7DefSegment>>(MethodBase.GetCurrentMethod(),listHL7DefMessageNums);
			}
			return _HL7DefSegmentCache.GetRowsNow().Where(x => listHL7DefMessageNums.Contains(x.HL7DefMessageNum)).OrderBy(x => x.ItemOrder).ThenBy(x => x.HL7DefSegmentNum).ToList();
		}

		///<summary>Gets deep list from cache.</summary>
		public static List<HL7DefSegment> GetDeepFromCache(long hL7DefMessageNum) {
			List<HL7DefSegment> listHL7DefSegmentsRet=new List<HL7DefSegment>();
			List<HL7DefSegment> listHL7DefSegments=GetDeepCopy(false);
			for(int i=0;i<listHL7DefSegments.Count;i++) {
				if(listHL7DefSegments[i].HL7DefMessageNum==hL7DefMessageNum) {
					listHL7DefSegmentsRet.Add(listHL7DefSegments[i]);
					listHL7DefSegmentsRet[listHL7DefSegmentsRet.Count-1].hl7DefFields=HL7DefFields.GetFromCache(listHL7DefSegments[i].HL7DefSegmentNum);
				}
			}
			return listHL7DefSegmentsRet;
		}

		///<summary>Gets a full deep list of all Segments for this message from the database.</summary>
		public static List<HL7DefSegment> GetDeepFromDb(long hL7DefMessageNum) {
			return GetDeepFromDb(new List<long> { hL7DefMessageNum });
		}

		///<summary>READS-SETUP: the segments of these messages with their fields, each list read once.</summary>
		public static List<HL7DefSegment> GetDeepFromDb(List<long> listHL7DefMessageNums) {
			List<HL7DefSegment> listHL7DefSegments=GetShallowFromDb(listHL7DefMessageNums);
			ILookup<long,HL7DefField> lookupFields=HL7DefFields.GetFromDb(listHL7DefSegments.Select(x => x.HL7DefSegmentNum).ToList()).ToLookup(x => x.HL7DefSegmentNum);
			listHL7DefSegments.ForEach(x => x.hl7DefFields=lookupFields[x.HL7DefSegmentNum].ToList());
			return listHL7DefSegments;
		}

		///<summary>Why a message header segment (MSH at order 0) cannot be saved with its fields as they are, or "". A new segment has no fields yet.</summary>
		public static string GetHeaderProblem(HL7DefSegment hL7DefSegment) {
			Meth.NoCheckMiddleTierRole();
			if(hL7DefSegment.ItemOrder!=0 || hL7DefSegment.SegmentName!=SegmentNameHL7.MSH || hL7DefSegment.hl7DefFields==null) {
				return "";
			}
			for(int i=0;i<hL7DefSegment.hl7DefFields.Count;i++) {
				if(hL7DefSegment.hl7DefFields[i].FieldName=="separators^~\\&" && hL7DefSegment.hl7DefFields[i].OrdinalPos!=1) {//we force the separators^~\\& to be in field 1 of the message header segment or we will not know how to split the messageType field (usually messageType^eventType, but the '^' is defined in the separator segment) to get the message type
					return "The separators^~\\& field must be in position 1 of the message header segment.";
				}
				if(hL7DefSegment.hl7DefFields[i].FieldName=="messageType" && hL7DefSegment.hl7DefFields[i].OrdinalPos!=8) {//we force messageType to be in field 8 of the message header segment or we will not be able to retrieve a definition for this type of message when processing
					return "The messageType field must be in position 8 of the message header segment.";
				}
			}
			return "";
		}

		///<summary></summary>
		public static long Insert(HL7DefSegment hL7DefSegment) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				hL7DefSegment.HL7DefSegmentNum=Meth.GetLong(MethodBase.GetCurrentMethod(),hL7DefSegment);
				return hL7DefSegment.HL7DefSegmentNum;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("hl7defsegment");
			return Crud.HL7DefSegmentCrud.Insert(hL7DefSegment);
		}

		///<summary></summary>
		public static void Update(HL7DefSegment hL7DefSegment) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),hL7DefSegment);
				return;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("hl7defsegment");
			Crud.HL7DefSegmentCrud.Update(hL7DefSegment);
		}

		///<summary></summary>
		public static void Delete(long hL7DefSegmentNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),hL7DefSegmentNum);
				return;
			}
			Api.SetupLists.SetupListsApi.CheckNotRouted("hl7defsegment");
			string command= "DELETE FROM hl7defsegment WHERE HL7DefSegmentNum = "+POut.Long(hL7DefSegmentNum);
			Db.NonQ(command);
		}

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<HL7DefSegment> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<HL7DefSegment>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM hl7defsegment WHERE PatNum = "+POut.Long(patNum);
			return Crud.HL7DefSegmentCrud.SelectMany(command);
		}

		///<summary>Gets one HL7DefSegment from the db.</summary>
		public static HL7DefSegment GetOne(long hL7DefSegmentNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<HL7DefSegment>(MethodBase.GetCurrentMethod(),hL7DefSegmentNum);
			}
			return Crud.HL7DefSegmentCrud.SelectOne(hL7DefSegmentNum);
		}

		*/
	}
}
