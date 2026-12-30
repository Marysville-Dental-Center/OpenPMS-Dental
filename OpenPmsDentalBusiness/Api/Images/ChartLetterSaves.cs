// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 3.13 and 4.3): chart letters through the OpenPMS API, which writes the file and the row together: a new letter, a new
// version with each save in the word processor, the properties with the signature, delete, an edit found on this computer, and a file that somebody changed outside.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using CodeBase;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>Who opened a chart letter for editing in this run of the program, while they were signed in: each save in the word processor is their version, also after they
	///signed off, as the program always recorded it. Made only from the user signed in now and kept in memory with the open letter; never made from a file of an earlier run.</summary>
	public sealed class ChartLetterOpener {
		internal long UserNum { get; }
		internal ApiAuthMethod AuthMethod { get; }

		private ChartLetterOpener(Userod userod) {
			UserNum=userod.UserNum;
			AuthMethod=ApiConnection.GetAuthMethod(userod);
		}

		///<summary>Null when that is not the user signed in now.</summary>
		public static ChartLetterOpener? OfSignedInUser(long userNum) {
			Userod? userod=Security.CurUser;
			return userod==null || userNum<=0 || userod.UserNum!=userNum ? null : new ChartLetterOpener(userod);
		}
	}

	public static class ChartLetterSaves {
		public const string What="chart letter";
		public const string CodeNotCurrent="not_current";
		private const string _pathName="DocNum";
		private static readonly object _lock=new object();
		///<summary>New letters whose save got no answer, by what they are and their day, with the key and the time they were sent with.</summary>
		private static readonly Dictionary<string,(Guid fileKey,DateTime dateCreated)> _dictNewKept=new Dictionary<string,(Guid,DateTime)>(StringComparer.Ordinal);

		#region Content
		///<summary>Files a new letter by the signed-in user. extension: with its dot. When no answer came, the same letter made again on the same day is sent as it was the first time,
		///so it is found, not doubled; its time is that of the first try then.</summary>
		public static Document Create(long patNum,byte[] arrayFile,string extension,string description,long provNum,DateTime dateCreated) {
			JsonObject letter=new JsonObject { ["PatNum"]=patNum,["Description"]=description,["ProvNum"]=SetupListCalls.ToKey(provNum),["Extension"]=extension };
			string kept=(Security.CurUser?.UserNum??0).ToString(CultureInfo.InvariantCulture)+" "+dateCreated.ToString("yyyyMMdd",CultureInfo.InvariantCulture)+" "
				+Convert.ToHexString(SHA256.HashData(arrayFile))+" "+letter.ToJsonString();
			(Guid fileKey,DateTime dateCreated) sent;
			lock(_lock) {
				if(!_dictNewKept.TryGetValue(kept,out sent)) {
					sent=(Guid.NewGuid(),dateCreated);
					_dictNewKept[kept]=sent;
				}
			}
			letter["DateCreated"]=ToText(sent.dateCreated);
			bool isAnswered=true;
			try {
				return ToDocument(ImagesCalls.SendFile<ChartLetter>(ApiOperations.CreateChartLetter,"Letter",letter,arrayFile,sent.fileKey).Value!);
			}
			catch(ApiException ex) when(ImagesCalls.IsWithoutAnswer(ex)) {
				isAnswered=false;
				throw;
			}
			finally {
				if(isAnswered) {
					lock(_lock) {
						_dictNewKept.Remove(kept);
					}
				}
			}
		}

		///<summary>Files the letter's next version: null when the current one has the same content. Refused with CodeNotCurrent when somebody else saved a version or deleted the
		///letter meanwhile. The same edit of the same version sent again, after an answer that never came, is answered with the version that was made. It is the version of who
		///opened the letter; chartLetterOpener null: of the user signed in.</summary>
		public static Document? SaveNewVersion(long docNum,byte[] arrayFile,ChartLetterOpener? chartLetterOpener=null) {
			ChartLetter chartLetter=SendVersion(docNum,arrayFile,chartLetterOpener).Value!;
			return chartLetter.DocNum==docNum ? null : ToDocument(chartLetter);
		}

		///<summary>The one save that may be made in the name of somebody who is not signed in now (agreed with the API's session, 2026-12-24): through the opener's session
		///while that is open, else through a short one of theirs, which sends this save alone and ends whatever became of it. It is no sign-in, so no line in the security log
		///says one. The API refuses a hidden or locked-out user, and checks the permission. No other operation takes this way: it is private and builds the call itself
		///(LettersAndEobsRouteTests, OnlyALettersVersion_IsSavedForSomebodyWhoSignedOff).</summary>
		private static ApiResponse<ChartLetter> SendVersion(long docNum,byte[] arrayFile,ChartLetterOpener? chartLetterOpener) {
			ApiCall apiCall=ImagesCalls.MakeFileCall(ApiOperations.SaveChartLetterVersion,"Version",new JsonObject(),arrayFile,MakeFileKey("version",docNum,arrayFile),
				ImagesCalls.Path(_pathName,docNum));
			if(chartLetterOpener==null || Security.CurUser?.UserNum==chartLetterOpener.UserNum) {
				try {
					ApiSession apiSession=ImagesCalls.GetSession();
					if(chartLetterOpener==null || apiSession.UserNum==chartLetterOpener.UserNum) {//else somebody else signed in this moment
						return ImagesCalls.SendFile<ChartLetter>(apiSession,apiCall);
					}
				}
				catch(ApiException ex) when(chartLetterOpener!=null && ApiSession.IsTimedOutException(ex)) {
					ApiLog.Write("MA-ROUTE-FORMS: the session timed out while a chart letter was edited; its version is sent in one of its own.");
				}
			}
			ApiTransport apiTransport=ApiRows.FuncGetSessionOverride?.Invoke().Transport??ApiConnection.GetTransport();
			ApiSession apiSessionOpener=ApiSession.Open(apiTransport,TimeProvider.System,chartLetterOpener!.UserNum,chartLetterOpener.AuthMethod,ODEnvironment.MachineName,
				logComputerName:Security.GetComplexComputerName());
			try {
				return ImagesCalls.SendFile<ChartLetter>(apiSessionOpener,apiCall);
			}
			finally {
				if(!apiSessionOpener.SignOut()) {
					ApiLog.Write("MA-ROUTE-FORMS: the session of a chart letter's version could not be signed out; the API ends it by inactivity.");
				}
			}
		}

		///<summary>Files an edited copy found on this computer: as the next version, or as a letter of its own when its version is no longer current. Null when it was stored
		///already.</summary>
		public static Document? Recover(long patNum,long docNumBase,string title,string extension,byte[] arrayFile) {
			JsonObject edit=new JsonObject { ["PatNum"]=patNum,["BaseDocNum"]=docNumBase,["Title"]=title,["Extension"]=extension };
			ChartLetterRecovered chartLetterRecovered=ImagesCalls.SendFile<ChartLetterRecovered>(ApiOperations.RecoverChartLetterEdit,"Edit",edit,arrayFile,
				MakeFileKey("recover",docNumBase,arrayFile)).Value!;
			return chartLetterRecovered.Result=="Unchanged" ? null : ToDocument(chartLetterRecovered.Letter);
		}

		///<summary>The same for the same edit, so that nothing has to be kept beside the edited copy.</summary>
		private static Guid MakeFileKey(string use,long docNum,byte[] arrayFile) {
			string text=use+" "+docNum.ToString(CultureInfo.InvariantCulture)+" "+Convert.ToHexString(SHA256.HashData(arrayFile));
			return new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(text)).AsSpan(0,16));
		}
		#endregion Content

		#region Properties, delete
		///<summary>Saves what differs of the letter's date, description and provider, and what was done in its signature box (ToSent; null for nothing). Returns false when there
		///was nothing to save. Refused when somebody changed the letter since documentOld was read.</summary>
		public static bool Update(Document document,Document documentOld,JsonObject? signature) {
			JsonObject body=signature?.DeepClone().AsObject()??new JsonObject();
			if(document.DateCreated!=documentOld.DateCreated) {
				body["DateCreated"]=ToText(document.DateCreated);
			}
			if((document.Description??"")!=(documentOld.Description??"")) {
				body["Description"]=document.Description??"";
			}
			if(document.ProvNum!=documentOld.ProvNum) {
				body["ProvNum"]=SetupListCalls.ToKey(document.ProvNum);
			}
			if(body.Count==0) {
				return false;
			}
			ChartLetterState chartLetterState=ReadState(document.DocNum);
			if(ToSecond(PracticeClock.FromApi(chartLetterState.DateCreated))!=ToSecond(documentOld.DateCreated) || chartLetterState.Description!=(documentOld.Description??"")
				|| (chartLetterState.ProvNum??0)!=documentOld.ProvNum || chartLetterState.IsSigned!=((documentOld.Signature??"")!="")
				|| !ChartLetters.HashesMatch(chartLetterState.ChartLetterHash,documentOld.ChartLetterHash))
			{
				throw SetupListCalls.MakeChangedElsewhere(ApiOperations.UpdateChartLetter,What);
			}
			ImagesCalls.Save<ChartLetter>(document,ApiOperations.UpdateChartLetter,body,ImagesCalls.Path(_pathName,document.DocNum),chartLetterState.ETag,What);
			return true;
		}

		///<summary>What was done in the box: a pad's own text with the hash it encrypted with, an electronic signature, a drawing, or its removal. listStrokes: null for an
		///electronic one.</summary>
		public static JsonObject ToSent(bool isBlank,bool isTopaz,Func<string,string> funcGetSignature,List<List<PointF>>? listStrokes,SizeF sizeBox,string keyText) {
			if(isBlank) {
				return FormSignatures.MakeCleared();
			}
			if(isTopaz) {
				string signature=funcGetSignature(keyText);
				return signature=="" ? FormSignatures.MakeCleared() : new JsonObject { ["Device"]=new JsonObject { ["Signature"]=signature,["KeyText"]=keyText } };
			}
			return listStrokes==null ? new JsonObject { ["Digital"]=true } : FormSignatures.ToSent(listStrokes,sizeBox);
		}

		///<summary>Marks the letter deleted.</summary>
		public static void Delete(long docNum) {
			ChartLetterState chartLetterState=ReadState(docNum);
			ImagesCalls.Save<ApiEmpty>(new object(),ApiOperations.DeleteChartLetter,null,ImagesCalls.Path(_pathName,docNum),chartLetterState.ETag,What);
		}

		///<summary>READS-TP. The letter as it is stored now, whatever its status, with its note and signature; null when there is no such letter. Throws ApiException.</summary>
		public static Document? Get(long docNum) {
			ChartLetterState chartLetterState;
			try {
				chartLetterState=ReadState(docNum);
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
			if(!Enum.TryParse(chartLetterState.Status,out EnumChartLetterStatus _)) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetChartLetter.OperationId,nameof(ChartLetterState.Status));//ToDocument would take it for a current one
			}
			Document document=ToDocument(new ChartLetter { DocNum=chartLetterState.DocNum,PatNum=chartLetterState.PatNum,DateCreated=chartLetterState.DateCreated,Description=chartLetterState.Description,
				ProvNum=chartLetterState.ProvNum,UserNum=chartLetterState.UserNum,FileName=chartLetterState.FileName,Status=chartLetterState.Status,ChartLetterHash=chartLetterState.ChartLetterHash });
			document.Note=chartLetterState.Note;
			document.Signature=chartLetterState.Signature;
			document.SigIsTopaz=chartLetterState.SigIsTopaz;
			return document;
		}

		///<summary>READS-TP: ChartLetters.GetHashTableForPatient: every version of the patient's chart letters, replaced and deleted ones too, with the hash of its content. Throws ApiException.</summary>
		public static DataTable GetHashTable(long patNum) {
			DataTable table=new DataTable();
			table.Columns.Add(nameof(ChartLetter.DocNum),typeof(long));
			table.Columns.Add(nameof(ChartLetter.ChartLetterHash),typeof(string));
			foreach(ChartLetter chartLetter in ImagesCalls.Read<ListChartLettersResponse>(ApiOperations.ListChartLetters,null,("PatNum",patNum.ToString(CultureInfo.InvariantCulture)),("History","true")).Value!.Items) {
				table.Rows.Add(chartLetter.DocNum,chartLetter.ChartLetterHash);
			}
			return table;
		}

		private static ChartLetterState ReadState(long docNum) {
			ChartLetterState chartLetterState=ImagesCalls.Read<ChartLetterState>(ApiOperations.GetChartLetter,ImagesCalls.Path(_pathName,docNum)).Value!;
			return chartLetterState.ETag!="" ? chartLetterState : throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetChartLetter.OperationId,"ETag");
		}

		///<summary>The API looks at the file itself and logs only when it no longer matches. Nobody waits for it.</summary>
		public static void LogMismatch(long docNum) {
			ImagesCalls.Background.Run(() => ImagesCalls.Save<JsonObject>(new object(),ApiOperations.LogChartLetterMismatch,null,ImagesCalls.Path(_pathName,docNum)));
		}
		#endregion Properties, delete

		///<summary>The program's words for a refusal it has words for, else the API's.</summary>
		public static string GetText(ApiException apiException) {
			if(apiException.Code==CodeNotCurrent) {
				return Lans.g("ChartLetters","This chart letter was changed or deleted by another user. Your edits were not saved as a new version.");
			}
			if(apiException.Code=="user_not_available") {
				return Lans.g("ChartLetters","The user who opened this letter may no longer use the program.");
			}
			if(apiException.Code=="locked_out") {
				return Lans.g("ChartLetters","The user who opened this letter is locked out.");
			}
			if(apiException.Status==403 && apiException.OperationId==ApiOperations.SaveChartLetterVersion.OperationId) {//not one of the session: this computer is refused then
				return Lans.g("ChartLetters","The user who opened this letter may not edit it any more: the permission, or its date limit.");
			}
			return apiException.Message;
		}

		///<summary>Where an edit that was not stored is, and what to do. The scan that offers kept edits leaves out the letters that this program still follows, so it has to be
		///started again first.</summary>
		public static string GetKeptText(string folder) {
			return Lans.g("ChartLetters","The edit is not lost. It is kept on this computer in:")+"\r\n"+folder+"\r\n\r\n"
				+Lans.g("ChartLetters","To store it, close the program, start it again and open the patient's chart on this computer. Whoever may edit chart letters is then asked "
				+"whether to store it.");
		}

		private static DateTime ToSecond(DateTime dateTime) {
			return new DateTime(dateTime.Ticks-dateTime.Ticks%TimeSpan.TicksPerSecond);
		}

		private static string? ToText(DateTime dateTime) {
			return PracticeClock.ToApiText(dateTime);
		}

		private static Document ToDocument(ChartLetter chartLetter) {
			return new Document { DocNum=chartLetter.DocNum,PatNum=chartLetter.PatNum,DateCreated=PracticeClock.FromApi(chartLetter.DateCreated),Description=chartLetter.Description,
				ProvNum=chartLetter.ProvNum??0,UserNum=chartLetter.UserNum??0,FileName=chartLetter.FileName,ImgType=ImageType.File,DocCategory=0,
				ChartLetterStatus=(byte)(Enum.TryParse(chartLetter.Status,out EnumChartLetterStatus status) ? status : EnumChartLetterStatus.Current),
				ChartLetterHash=chartLetter.ChartLetterHash,Note="",Signature="",RawBase64="",Thumbnail="",ToothNumbers="",ExternalGUID="" };
		}
	}
}
