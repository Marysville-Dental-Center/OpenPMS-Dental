using System.Collections.Generic;
using System.Reflection;

namespace OpenPmsDentalBusiness{
	///<summary></summary>
	public class EhrLabNotes {
		///<summary></summary>
		public static List<EhrLabNote> GetForLab(long ehrLabNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EhrLabNote>>(MethodBase.GetCurrentMethod(),ehrLabNum);
			}
			if(Api.Clinical.EhrLabReads.IsOn()) {//READS-EHR: an order that came without its other rows
				return Api.Clinical.EhrLabReads.ReadChildren(ehrLabNum,x => x.ListEhrLabNotes);
			}
			string command="SELECT * FROM ehrlabnote WHERE EhrLabNum = "+POut.Long(ehrLabNum)+" AND EhrLabResultNum=0";
			return Crud.EhrLabNoteCrud.SelectMany(command);
		}

		///<summary>None for 0 or less: a result that is not stored yet has none, and 0 is on the notes that belong to an order and not to one of its results.</summary>
		public static List<EhrLabNote> GetForLabResult(long ehrLabResultNum) {
			if(ehrLabResultNum<=0) {
				return new List<EhrLabNote>();
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EhrLabNote>>(MethodBase.GetCurrentMethod(),ehrLabResultNum);
			}
			if(Api.Clinical.EhrLabReads.IsOn()) {//READS-EHR: an order that came without its other rows
				return Api.Clinical.EhrLabReads.ReadNotesOfResult(ehrLabResultNum);
			}
			string command="SELECT * FROM ehrlabnote WHERE EhrLabResultNum="+POut.Long(ehrLabResultNum);
			return Crud.EhrLabNoteCrud.SelectMany(command);
		}

		///<summary>Deletes notes for lab results too.</summary>
		public static void DeleteForLab(long ehrLabNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrLabNum);
				return;
			}
			string command="DELETE FROM ehrlabnote WHERE EhrLabNum = "+POut.Long(ehrLabNum);
			Db.NonQ(command);
		}

		///<summary></summary>
		public static long Insert(EhrLabNote ehrLabNote) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				ehrLabNote.EhrLabNoteNum=Meth.GetLong(MethodBase.GetCurrentMethod(),ehrLabNote);
				return ehrLabNote.EhrLabNoteNum;
			}
			return Crud.EhrLabNoteCrud.Insert(ehrLabNote);
		}

		/*
		Only pull out the methods below as you need them.  Otherwise, leave them commented out.

		///<summary></summary>
		public static List<EhrLabNote> Refresh(long patNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<EhrLabNote>>(MethodBase.GetCurrentMethod(),patNum);
			}
			string command="SELECT * FROM ehrlabnote WHERE PatNum = "+POut.Long(patNum);
			return Crud.EhrLabNoteCrud.SelectMany(command);
		}

		///<summary>Gets one EhrLabNote from the db.</summary>
		public static EhrLabNote GetOne(long ehrLabNoteNum){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				return Meth.GetObject<EhrLabNote>(MethodBase.GetCurrentMethod(),ehrLabNoteNum);
			}
			return Crud.EhrLabNoteCrud.SelectOne(ehrLabNoteNum);
		}

		///<summary></summary>
		public static void Update(EhrLabNote ehrLabNote){
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT){
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrLabNote);
				return;
			}
			Crud.EhrLabNoteCrud.Update(ehrLabNote);
		}

		///<summary></summary>
		public static void Delete(long ehrLabNoteNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),ehrLabNoteNum);
				return;
			}
			string command= "DELETE FROM ehrlabnote WHERE EhrLabNoteNum = "+POut.Long(ehrLabNoteNum);
			Db.NonQ(command);
		}
		*/
	}
}