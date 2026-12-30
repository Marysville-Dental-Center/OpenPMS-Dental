using System;
using System.Collections;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Reflection;
using Newtonsoft.Json;
using CodeBase;
using System.Text;
using System.Linq;
using System.Text.RegularExpressions;
using System.IO;

namespace OpenPmsDentalBusiness {
	public class AutoNotes {
		#region Cache Pattern

		private class AutoNoteCache : CacheListAbs<AutoNote> {
			protected override List<AutoNote> GetCacheFromDb() {
				string command="SELECT * FROM autonote ORDER BY AutoNoteName";
				return Crud.AutoNoteCrud.SelectMany(command);
			}
			protected override List<AutoNote> TableToList(DataTable table) {
				return Crud.AutoNoteCrud.TableToList(table);
			}
			protected override AutoNote Copy(AutoNote autoNote) {
				return autoNote.Copy();
			}
			protected override DataTable ListToTable(List<AutoNote> listAutoNotes) {
				return Crud.AutoNoteCrud.ListToTable(listAutoNotes,"AutoNote");
			}
			protected override void FillCacheIfNeeded() {
				AutoNotes.GetTableFromCache(false);
			}
		}
		
		///<summary>The object that accesses the cache in a thread-safe manner.</summary>
		private static AutoNoteCache _autoNoteCache=new AutoNoteCache();

		public static List<AutoNote> GetDeepCopy(bool isShort=false) {
			return _autoNoteCache.GetDeepCopy(isShort);
		}

		public static List<AutoNote> GetWhere(Predicate<AutoNote> match,bool isShort=false) {
			return _autoNoteCache.GetWhere(match,isShort);
		}

		public static bool GetExists(Predicate<AutoNote> match,bool isShort=false) {
			return _autoNoteCache.GetExists(match,isShort);
		}

		private static AutoNote GetFirstOrDefault(Func<AutoNote,bool> match,bool isShort=false) {
			return _autoNoteCache.GetFirstOrDefault(match,isShort);
		}

		///<summary>Refreshes the cache and returns it as a DataTable. This will refresh the ClientWeb's cache and the ServerWeb's cache.</summary>
		public static DataTable RefreshCache() {
			return GetTableFromCache(true);
		}

		///<summary>Fills the local cache with the passed in DataTable.</summary>
		public static void FillCacheFromTable(DataTable table) {
			_autoNoteCache.FillCacheFromTable(table);
		}

		///<summary>Always refreshes the ClientWeb's cache.</summary>
		public static DataTable GetTableFromCache(bool doRefreshCache) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				DataTable table=Meth.GetTable(MethodBase.GetCurrentMethod(),doRefreshCache);
				_autoNoteCache.FillCacheFromTable(table);
				return table;
			}
			return _autoNoteCache.GetTableFromCache(doRefreshCache);
		}

		public static void ClearCache() {
			_autoNoteCache.ClearCache();
		}
		#endregion Cache Pattern

		///<summary></summary>
		public static long Insert(AutoNote autoNote) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				autoNote.AutoNoteNum=Meth.GetLong(MethodBase.GetCurrentMethod(),autoNote);
				return autoNote.AutoNoteNum;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.SetupLists.SetupListOperations.GetAdapter<AutoNote>(Api.Rows.ApiRowTables.Get(typeof(AutoNote))).Insert(autoNote);
			}
			return Crud.AutoNoteCrud.Insert(autoNote);
		}

		public static void InsertBatch(List<SerializableAutoNote> listSerializableAutoNotes) {
			if(listSerializableAutoNotes==null || listSerializableAutoNotes.Count==0) {
				return;
			}
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),listSerializableAutoNotes);
				return;
			}
			List<AutoNote> listAutoNotes=new List<AutoNote>();
			for(int i=0;i<listSerializableAutoNotes.Count;i++) {
				AutoNote newNote=new AutoNote();
				newNote.AutoNoteName=listSerializableAutoNotes[i].AutoNoteName;
				newNote.Category=0;//It would be too error-prone trying to select the category, so we'll just leave it as 0.
				newNote.MainText=listSerializableAutoNotes[i].MainText;
				listAutoNotes.Add(newNote);
			}
			Api.SetupLists.SetupListCalls.CheckDirect("autonote");
			Crud.AutoNoteCrud.InsertMany(listAutoNotes);
		}

		///<summary>autoNoteOld is the row as the window loaded it: a routed save (MA-ROUTE-1) is refused when someone else changed it since.</summary>
		public static void Update(AutoNote autoNote,AutoNote autoNoteOld) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),autoNote,autoNoteOld);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.SetupListOperations.GetAdapter<AutoNote>(Api.Rows.ApiRowTables.Get(typeof(AutoNote))).Update(autoNote,autoNoteOld);
				return;
			}
			Crud.AutoNoteCrud.Update(autoNote);
		}

		///<summary>Saves the auto note with its procedure codes (tidied by AutoNoteProcCodes.Tidy), as Edit Auto Note does. autoNoteOld and procCodesOld are
		///what the window loaded; autoNoteOld is null for a new note.</summary>
		public static void SaveWithProcCodes(AutoNote autoNote,AutoNote autoNoteOld,string procCodes,string procCodesOld) {
			Meth.NoCheckMiddleTierRole();
			bool isDirect=Api.SetupLists.SetupListCalls.IsDirect();
			if(!isDirect && procCodes!=procCodesOld) {//MA-ROUTE-1: the note with its codes is one save; without a change of them, the row's
				Api.SetupLists.ApiSetupRecords.SaveAutoNote(autoNote,autoNoteOld,procCodes,procCodesOld);
				return;
			}
			if(autoNoteOld==null) {
				Insert(autoNote);
			}
			else {
				Update(autoNote,autoNoteOld);
			}
			if(isDirect) {
				AutoNoteProcCodes.Save(autoNote.AutoNoteNum,procCodes);
			}
		}

		///<summary></summary>
		public static void Delete(long autoNoteNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),autoNoteNum);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				//The API deletes the note's procedure codes and the sheet fields that name it too.
				Api.SetupLists.SetupListOperations.GetAdapter<AutoNote>(Api.Rows.ApiRowTables.Get(typeof(AutoNote))).Delete(new AutoNote { AutoNoteNum=autoNoteNum });
				return;
			}
			string command="DELETE FROM autonote "
				+"WHERE AutoNoteNum = "+POut.Long(autoNoteNum);
			Db.NonQ(command);
			AutoNoteProcCodes.DeleteForAutoNote(autoNoteNum);//AUTONOTE-ARRIVE: its procedure codes go with it
		}

		///<summary>The AutoNoteNum a sheet field's value holds ("AutoNoteNum:268"), or 0 when the value is anything else. The whole number is read, so
		///note 1 is never taken for note 12.</summary>
		public static long GetNumFromFieldValue(string fieldValue) {
			Meth.NoCheckMiddleTierRole();
			const string prefix="AutoNoteNum:";
			if(fieldValue==null || !fieldValue.StartsWith(prefix,StringComparison.Ordinal)) {
				return 0;
			}
			if(!long.TryParse(fieldValue.Substring(prefix.Length),System.Globalization.NumberStyles.None,System.Globalization.CultureInfo.InvariantCulture,
				out long autoNoteNum))
			{
				return 0;
			}
			return autoNoteNum;
		}

		///<summary>Adds the auto notes and prompts of a file, logged, and returns how many of each were new. A prompt that is there already is left out, and one
		///that only has the name of one is renamed, with the notes that use it (AutoNoteControls.RemoveDuplicatesFromList; the OpenPMS API does the same).
		///</summary>
		public static (int countAutoNotes,int countAutoNoteControls) Import(TransferableAutoNotes transferableAutoNotes) {
			Meth.NoCheckMiddleTierRole();
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				return Api.SetupLists.ApiSetupRecords.ImportAutoNotes(transferableAutoNotes,transferableAutoNotes.AutoNotes,transferableAutoNotes.AutoNoteControls);
			}
			AutoNoteControls.RemoveDuplicatesFromList(transferableAutoNotes.AutoNoteControls,transferableAutoNotes.AutoNotes);
			AutoNoteControls.InsertBatch(transferableAutoNotes.AutoNoteControls);
			InsertBatch(transferableAutoNotes.AutoNotes);
			int countAutoNotes=transferableAutoNotes.AutoNotes.Count;
			int countAutoNoteControls=transferableAutoNotes.AutoNoteControls.Count;
			SecurityLogs.MakeLogEntry(EnumPermType.AutoNoteQuickNoteEdit,0,$"Auto Note Import. {countAutoNotes} new Auto Notes, {countAutoNoteControls} new Prompts");
			return (countAutoNotes,countAutoNoteControls);
		}

		///<summary>Changes only the category of an auto note, so a text another computer changed since the list was filled is kept.</summary>
		public static void UpdateCategory(long autoNoteNum,long category) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),autoNoteNum,category);
				return;
			}
			if(Api.ApiRouting.IsRouted(Api.ApiArea.SetupLists)) {
				Api.SetupLists.ApiSetupRecords.UpdateAutoNoteCategory(autoNoteNum,category);
				return;
			}
			string command="UPDATE autonote SET Category="+POut.Long(category)+" WHERE AutoNoteNum="+POut.Long(autoNoteNum);
			Db.NonQ(command);
		}

		public static string GetByTitle(string autoNoteTitle) {
			Meth.NoCheckMiddleTierRole();
			AutoNote autoNote=GetFirstOrDefault(x => x.AutoNoteName==autoNoteTitle);
			if(autoNote==null) {
				return "";
			}
			return autoNote.MainText;
		}

		/// <summary>Receives a list of AutoNotes and returns a list of AutoNotes ready for JSON serialization
		/// (currently only used for exporting AutoNotes).</summary>
		public static List<SerializableAutoNote> GetSerializableAutoNotes(List<AutoNote> listAutoNotes) {
			Meth.NoCheckMiddleTierRole();
			return listAutoNotes.Select(x => new SerializableAutoNote(x)).ToList();
		}

		///<summary>Gets an AutoNote by primary key from the database for the API. Returns null if not found.</summary>
		public static AutoNote GetAutoNoteForApi(long autoNoteNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<AutoNote>(MethodBase.GetCurrentMethod(),autoNoteNum);
			}
			return Crud.AutoNoteCrud.SelectOne(autoNoteNum);
		}

		///<summary>Returns the AutoNoteName from the passed in promptRepsonse. Returns empty string if no valid AutoNote is found.</summary>
		public static string GetAutoNoteName(string promptResponse) {
			string retVal="";
			Stack<int> stackBrackets=new Stack<int>();
			//The AutoNoteResponseText should be in format "Auto Note Response Text : {AutoNoteName}". Go through each of the charactors in promptResponse
			//and find each of the possible AutoNote names. We need to do this in case the AutoNote name has brackets("{,}") in the name. 
			for(int posCur=0;posCur<promptResponse.Length;posCur++) {
				if(promptResponse[posCur]=='{') {
					stackBrackets.Push(posCur);//add the position of the '{' to the stack.
					continue;
				}
				if(promptResponse[posCur]!='}' || stackBrackets.Count()==0) {//continue if the the stack does not have an open '{', or this is not a '}'
					continue;
				}
				//The posOpenBracket will include the '{'. We will have to remove it.
				int posOpenBracket=stackBrackets.Peek();
				//Get the length of the possible autonote. The length will include the closing '}'. We will also need to remove it.
				int length=posCur-posOpenBracket;
				if(length<1) {
					stackBrackets.Pop();
					continue;
				}
				//Get string of possible AutoNoteName. Remove the bracket from the beginning and end. 
				string autoNoteName=promptResponse.Substring(posOpenBracket+1,length-1);
				if(!string.IsNullOrEmpty(autoNoteName) && AutoNotes.IsValidAutoNote(autoNoteName)) {
					retVal=autoNoteName;
					break;
				}
				//no match found. Remove position from stack and continue.
				stackBrackets.Pop();
			}
			return retVal;//could be empty string if no valid autonote name is found
		}

		///<summary>What a response that names an auto note ("Response text : {AutoNoteName}") writes itself: the text left of the colon on a line of its
		///own; "" without a colon.</summary>
		public static string GetResponseText(string promptResponse) {
			Meth.NoCheckMiddleTierRole();
			int colonPos=promptResponse.IndexOf(":");
			return colonPos==-1 ? "" : promptResponse.Substring(0,colonPos)+"\r\n";
		}

		///<summary>The auto note a response names, as it is put in after the response's own text: without the line end auto notes are saved with. ""
		///when there is none of this name.</summary>
		public static string GetNestedText(string autoNoteName) {
			Meth.NoCheckMiddleTierRole();
			return GetByTitle(autoNoteName).TrimEnd('\n').TrimEnd('\r');
		}

		///<summary>Returns true if there is a valid AutoNote for the passed in AutoNoteName.</summary>
		public static bool IsValidAutoNote(string autoNoteName) {
			Meth.NoCheckMiddleTierRole();
			AutoNote autoNote=GetFirstOrDefault(x => x.AutoNoteName==autoNoteName);
			return autoNote!=null;
		}

		///<summary>Sets the autonote.Category=0 for the autonote category DefNum provided.  Returns the number of rows updated.</summary>
		public static long RemoveFromCategory(long autoNoteCatDefNum) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),autoNoteCatDefNum);
			}
			Api.SetupLists.SetupListCalls.CheckDirect("autonote");
			string command="UPDATE autonote SET Category=0 WHERE Category="+POut.Long(autoNoteCatDefNum);
			return Db.NonQ(command);
		}

		///<summary>The other way: null when the text is not such a file.</summary>
		public static TransferableAutoNotes ReadFromJson(string json) {
			Meth.NoCheckMiddleTierRole();
			TransferableAutoNotes transferableAutoNotes;
			try {
				transferableAutoNotes=JsonConvert.DeserializeObject<TransferableAutoNotes>(json);
			}
			catch(JsonException) {
				return null;
			}
			if(transferableAutoNotes?.AutoNotes==null || transferableAutoNotes.AutoNoteControls==null || transferableAutoNotes.AutoNotes.Contains(null) || transferableAutoNotes.AutoNoteControls.Contains(null)) {
				return null;
			}
			return transferableAutoNotes;
		}

		///<summary>Writes a set of serialized AutoNotes and AutoNoteControls in JSON format to the specified path.</summary>
		public static void WriteAutoNotesToJson(List<SerializableAutoNote> listSerializableAutoNotes,List<SerializableAutoNoteControl> listSerializableAutoNoteControls,
			string path) 
		{
			Meth.NoCheckMiddleTierRole();
			TransferableAutoNotes transferableAutoNotes=new TransferableAutoNotes(listSerializableAutoNotes,listSerializableAutoNoteControls);
			string json=JsonConvert.SerializeObject(transferableAutoNotes);
			File.WriteAllText(path,json);
		}
	}

	/// <summary>A helper class that minimizes the amount of information that will get serialized during export.</summary>
	public class SerializableAutoNote {
		///<summary>Corresponds to the AutoNote.AutoNoteName field.</summary>
		public string AutoNoteName;
		///<summary>Corresponds to the AutoNote.MainText field.</summary>
		public string MainText;

		///<summary>Required for serialization. Do not use.</summary>
		public SerializableAutoNote() {
		}

		public SerializableAutoNote(AutoNote autoNote) {
			AutoNoteName=autoNote.AutoNoteName;
			MainText=autoNote.MainText;
		}
	}

	/// <summary>A helper class that places the serialized AutoNote and AutoNoteControl lists under the umbrella of a single object
	/// (used for exporting to JSON file).</summary>
	public class TransferableAutoNotes {
		public List<SerializableAutoNote> AutoNotes;
		public List<SerializableAutoNoteControl> AutoNoteControls;

		/// <summary>Used for serialization only. Do not use.</summary>
		public TransferableAutoNotes() {
		}

		public TransferableAutoNotes(List<SerializableAutoNote> autoNotes,List<SerializableAutoNoteControl> autoNoteControls) {
			AutoNotes=autoNotes;
			AutoNoteControls=autoNoteControls;
		}
	}
}
