// MA-ROUTE-TASKS (docs/specs/api-tasks-commlog.md, 3.5 and 4.3): commlogs through the OpenPMS API: an entry of the Commlog window with its autosave, what the program
// records by itself, a referral source's entries, a delete and the recall list's undo. The API writes the lines of the security log.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.TasksArea {
	public static class CommlogSaves {
		public const string What="commlog entry";
		public const string CodeTextMessage="text_message";
		private const string _codeNotNew="not_new";
		///<summary>The most entries one request takes.</summary>
		private const int _countMax=500;

		#region Added
		///<summary>What the program records by itself, all or none of up to 500, each getting its number. saved: what the program saves, with which the key of a try that got no answer
		///is kept. The entries of a recall list that were there already today get those entries' numbers.</summary>
		public static void InsertMany(object saved,List<Commlog> listCommlogs,CommlogOrigin commlogOrigin,TimeSpan? timeout=null) {
			for(int i=0;i<listCommlogs.Count;i+=_countMax) {
				InsertUpTo500(i==0 ? saved : listCommlogs[i],listCommlogs.GetRange(i,Math.Min(_countMax,listCommlogs.Count-i)),commlogOrigin,timeout);
			}
		}

		private static void InsertUpTo500(object saved,List<Commlog> listCommlogs,CommlogOrigin commlogOrigin,TimeSpan? timeout) {
			if(commlogOrigin!=CommlogOrigin.TextMessage) {//that is what was sent, as it was sent
				listCommlogs.ForEach(x => x.Note=TypedNotes.OfCommlog(x.Note,null,x.PatNum));
			}
			ApiOperation apiOperation=ApiOperations.CreateCommlogs;
			JsonObject body=new JsonObject { ["Origin"]=commlogOrigin.ToString(),["Items"]=new JsonArray(listCommlogs.Select(x => (JsonNode?)ToItem(x,commlogOrigin)).ToArray()) };
			JsonObject jsonObjectAnswer=TaskCalls.Save<JsonObject>(saved,apiOperation,body,isCreating:true,timeout:timeout).Value!;
			List<JsonObject> listItems=(jsonObjectAnswer["Items"] as JsonArray)?.OfType<JsonObject>().ToList()??new List<JsonObject>();
			if(listItems.Count!=listCommlogs.Count || listItems.Any(x => !(x["Commlog"] is JsonObject))) {
				throw ApiRowValues.MakeInvalidAnswer(apiOperation.OperationId,"Items");
			}
			for(int i=0;i<listCommlogs.Count;i++) {
				TakeStored(listCommlogs[i],TaskCalls.ToRow<Commlog>(listItems[i]["Commlog"]!.AsObject(),apiOperation));
			}
		}

		private static JsonObject ToItem(Commlog commlog,CommlogOrigin commlogOrigin) {
			if(!string.IsNullOrEmpty(commlog.Signature)) {
				throw new ArgumentException("An entry the program records by itself is not signed.",nameof(commlog));
			}
			JsonObject jsonObject=TaskCalls.ToCreate(commlog);
			//The author is the signed-in user, as in every caller; the API takes no other.
			jsonObject.Remove(nameof(Commlog.UserNum));
			jsonObject.Remove(nameof(Commlog.Signature));
			jsonObject.Remove(nameof(Commlog.SigIsTopaz));
			if(commlogOrigin==CommlogOrigin.RecallList || commlogOrigin==CommlogOrigin.ReactivationList) {
				jsonObject.Remove(nameof(Commlog.CommDateTime));//always now
				jsonObject.Remove(nameof(Commlog.CommType));
				jsonObject["TypeAuto"]=(commlogOrigin==CommlogOrigin.RecallList ? CommItemTypeAuto.RECALL : CommItemTypeAuto.REACT).ToString();
			}
			return jsonObject;
		}

		///<summary>A new entry of the Commlog window; it gets its number and when it was entered. saved: the window, which sends an entry whose save got no answer again as it was
		///and then changes it to what is shown now, so that nothing is entered twice and nothing typed since is lost.</summary>
		internal static void InsertOfWindow(object saved,Commlog commlog,bool isAutosave,TimeSpan? timeout=null) {
			commlog.Note=TypedNotes.OfCommlog(commlog.Note,null,commlog.PatNum);
			ApiOperation apiOperation=ApiOperations.CreateCommlog;
			bool wasAutosave=TaskCalls.GetKept(saved)?.Body["Autosave"]!=null;
			ApiResponse<JsonObject>? apiResponseBefore=TaskCalls.SendKeptAgain<JsonObject>(saved,apiOperation,timeout);
			if(apiResponseBefore!=null) {
				Commlog commlogStored=TaskCalls.ToRow<Commlog>(apiResponseBefore.Value!,apiOperation);
				TakeStored(commlog,commlogStored);

				if((wasAutosave && !isAutosave) || !TaskCalls.IsSame(commlog,commlogStored)) {
					Update(commlog,commlogStored,isAutosave ? CommlogOfNew.Autosave : CommlogOfNew.Save,timeout);
				}
				return;
			}
			JsonObject body=MakeNew(commlog);
			if(isAutosave) {
				body["Autosave"]=true;
			}
			TakeStored(commlog,TaskCalls.ToRow<Commlog>(TaskCalls.Save<JsonObject>(saved,apiOperation,body,isCreating:true,timeout:timeout).Value!,apiOperation));
		}

		///<summary>The request that adds an entry of the window.</summary>
		internal static JsonObject MakeNew(Commlog commlog) {
			commlog.Note=TypedNotes.OfCommlog(commlog.Note,null,commlog.PatNum);
			JsonObject body=TaskCalls.ToCreate(commlog);
			if(string.IsNullOrEmpty(commlog.Signature)) {
				body.Remove(nameof(Commlog.Signature));
				body.Remove(nameof(Commlog.SigIsTopaz));
			}
			return body;
		}

		private static void TakeStored(Commlog commlog,Commlog commlogStored) {
			commlog.CommlogNum=commlogStored.CommlogNum;
			commlog.DateTEntry=commlogStored.DateTEntry;
			commlog.DateTStamp=commlogStored.DateTStamp;
		}

		#endregion Added

		#region Changed
		///<summary>Saves the columns that differ from the entry as it was loaded; the API's update also writes its line in the security log when nothing differs, as the window's
		///Save does. commlogOld null: compared with the entry as it is now. ofNew: the window that is still making the entry.</summary>
		public static void Update(Commlog commlog,Commlog? commlogOld,CommlogOfNew ofNew=CommlogOfNew.No,TimeSpan? timeout=null) {
			ApiOperation apiOperation=ApiOperations.UpdateCommlog;
			ApiResponse<JsonObject> apiResponse=Read(commlog.CommlogNum,timeout);
			Commlog commlogStored=TaskCalls.ToRow<Commlog>(apiResponse.Value!,ApiOperations.GetCommlog);
			commlog.Note=TypedNotes.OfCommlog(commlog.Note,() => (commlogOld??commlogStored).Note,commlog.PatNum);
			List<ApiRowField> listChanged=TaskCalls.GetChanged(commlog,commlogOld??commlogStored);
			if(commlogOld!=null && !TaskCalls.IsSame(commlogStored,commlogOld)) {
				if(listChanged.Count>0 && TaskCalls.IsSame(commlogStored,commlog)) {
					return;//saved already: its answer was lost
				}
				throw TaskCalls.MakeChangedElsewhere(apiOperation,What);
			}
			//The API makes whoever changes the entry or signs it its author, as the window does.
			JsonObject body=TaskCalls.ToBody(commlog,listChanged.Where(x => x.Column.Name!=nameof(Commlog.UserNum)));
			if(body.ContainsKey(nameof(Commlog.Signature))) {
				body[nameof(Commlog.SigIsTopaz)]=commlog.SigIsTopaz;//goes with it
			}
			if(body.Count==0) {
				body[nameof(Commlog.Note)]=apiResponse.Value![nameof(Commlog.Note)]?.DeepClone();//as it is, which is no change
			}
			JsonObject jsonObjectAnswer;
			if(ofNew==CommlogOfNew.No) {
				jsonObjectAnswer=Send(commlog,body,apiResponse.ETag,timeout);
			}
			else {
				JsonObject bodyOfNew=body.DeepClone().AsObject();
				bodyOfNew["OfNewEntry"]=ofNew.ToString();
				try {
					jsonObjectAnswer=Send(commlog,bodyOfNew,apiResponse.ETag,timeout);
				}
				catch(ApiException ex) when(ex.Code==_codeNotNew) {//open for longer than a day: a change like any other
					jsonObjectAnswer=Send(commlog,body,apiResponse.ETag,timeout);
				}
			}
			commlog.UserNum=TaskCalls.ToRow<Commlog>(jsonObjectAnswer,apiOperation).UserNum;
		}

		private static JsonObject Send(Commlog commlog,JsonObject body,string eTag,TimeSpan? timeout) {
			return TaskCalls.Save<JsonObject>(commlog,ApiOperations.UpdateCommlog,body,TaskCalls.Path("CommlogNum",commlog.CommlogNum),() => eTag,what:What,timeout:timeout).Value!;
		}

		private static ApiResponse<JsonObject> Read(long commlogNum,TimeSpan? timeout) {
			ApiResponse<JsonObject> apiResponse=TaskCalls.Read<JsonObject>(ApiOperations.GetCommlog,TaskCalls.Path("CommlogNum",commlogNum),timeout);
			return apiResponse.ETag!="" ? apiResponse : throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetCommlog.OperationId,"its ETag");
		}
		#endregion Changed

		#region Deleted
		///<summary>Whatever someone else changed in it since. Gone already: nothing to do. isAutosaveDiscarded: the window that is still making the entry was closed without
		///saving.</summary>
		public static void Delete(long commlogNum,bool isAutosaveDiscarded=false) {
			ApiOperation apiOperation=ApiOperations.DeleteCommlog;
			try {
				string eTag=Read(commlogNum,null).ETag;
				void Send(bool isDiscarded) {
					TaskCalls.Save<ApiEmpty>(new object(),apiOperation,null,TaskCalls.Path("CommlogNum",commlogNum),() => eTag,what:What,
						query:isDiscarded ? ((string,string)?)("Reason","AutosaveDiscarded") : null);
				}
				if(!isAutosaveDiscarded) {
					Send(false);
					return;
				}
				try {
					Send(true);
				}
				catch(ApiException ex) when(ex.Code==_codeNotNew) {
					Send(false);
				}
			}
			catch(ApiException ex) when(ex.Status==404) {
				return;
			}
			catch(ApiException ex) when(ex.Code==CodeTextMessage) {
				throw TaskCalls.MakeRefused(apiOperation,ex.Status,ex.Code,Lans.g("CommLogs","Not allowed to delete a commlog attached to a text message."),ex);
			}
		}

		///<summary>The recall list's entries of a day, unless there are not as many any more as the user was shown.</summary>
		public static void UndoRecall(DateTime date,int countExpected) {
			TaskCalls.Save<CommlogUndoResult>(new object(),ApiOperations.UndoRecallCommlogs,new UndoRecallCommlogsRequest { Date=DateOnly.FromDateTime(date),
				ExpectedCount=countExpected });
		}
		#endregion Deleted
	}

	///<summary>Whether a change is of an entry its window is still making: an autosave again, or Save at last.</summary>
	public enum CommlogOfNew {
		No,
		Autosave,
		Save,
	}

	///<summary>The entry of one Commlog window on its way to the API: added once, by an autosave or by Save, then changed. An autosave runs in the background, so every call waits
	///for the one before it. Thread-safe.</summary>
	public sealed class CommlogWindowSave {
		private readonly object _lock=new object();
		private readonly bool _isNew;
		///<summary>The entry as the program last knows it to be stored; null while it is not.</summary>
		private Commlog? _commlogStored;
		private bool _isTried;

		///<summary>commlog: as the window loaded it, IsNew for one that is not stored.</summary>
		public CommlogWindowSave(Commlog commlog) {
			_isNew=commlog.IsNew;
			_commlogStored=commlog.IsNew ? null : commlog.Copy();
		}

		///<summary>The window that always stays open adds another entry with each Save.</summary>
		public void StartAnother() {
			lock(_lock) {
				_commlogStored=null;
			}
		}

		///<summary>Stores the entry as it is given, which gets its number and author. Throws ApiException: nothing of what is shown is lost, and it can be called again.</summary>
		public void Save(Commlog commlog,bool isAutosave,TimeSpan? timeout=null) {
			lock(_lock) {
				_isTried=true;
				if(string.IsNullOrEmpty(commlog.Signature)) {
					commlog.SigIsTopaz=false;//an empty box of a pad is no pad's signature
				}
				if(_commlogStored==null) {
					CommlogSaves.InsertOfWindow(this,commlog,isAutosave,timeout);
				}
				else {
					commlog.CommlogNum=_commlogStored.CommlogNum;
					commlog.DateTEntry=_commlogStored.DateTEntry;
					CommlogSaves.Update(commlog,_commlogStored,!_isNew ? CommlogOfNew.No : isAutosave ? CommlogOfNew.Autosave : CommlogOfNew.Save,timeout);
				}
				_commlogStored=commlog.Copy();
			}
		}

		///<summary>A new entry's window was closed without saving: what an autosave stored, or may have stored, is deleted.</summary>
		public void Discard() {
			lock(_lock) {
				if(!_isNew || !_isTried) {
					return;
				}
				if(_commlogStored==null) {
					ApiResponse<JsonObject>? apiResponse=TaskCalls.SendKeptAgain<JsonObject>(this,ApiOperations.CreateCommlog);
					if(apiResponse==null) {
						return;
					}
					_commlogStored=TaskCalls.ToRow<Commlog>(apiResponse.Value!,ApiOperations.CreateCommlog);
				}
				CommlogSaves.Delete(_commlogStored.CommlogNum,isAutosaveDiscarded:true);
				_commlogStored=null;
			}
		}

		///<summary>The window's Delete. The user who is still making the entry needs no more for it than for making it.</summary>
		public void Delete() {
			lock(_lock) {
				if(_commlogStored==null) {
					return;
				}
				try {
					CommlogSaves.Delete(_commlogStored.CommlogNum);
				}
				catch(ApiForbiddenException) when(_isNew) {
					CommlogSaves.Delete(_commlogStored.CommlogNum,isAutosaveDiscarded:true);
				}
			}
		}

		///<summary>The request with which a new entry can be added later, for one whose save failed as the program closed, with the key of the try that may have reached the API;
		///null for an entry that is stored.</summary>
		public (JsonObject body,string idempotencyKey)? GetUnsent(Commlog commlog) {
			lock(_lock) {
				if(_commlogStored!=null) {
					return null;
				}
				try {
					ApiKeptSave? apiKeptSave=TaskCalls.GetKept(this);
					if(apiKeptSave!=null) {
						return (apiKeptSave.Body,apiKeptSave.IdempotencyKey);
					}
				}
				catch(ApiException) {
					//the API cannot be used at all: nothing was sent
				}
				return (CommlogSaves.MakeNew(commlog),Guid.NewGuid().ToString("N"));
			}
		}
	}
}
