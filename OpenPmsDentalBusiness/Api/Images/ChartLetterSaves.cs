// MA-ROUTE-FORMS (docs/specs/api-images-forms.md, 3.13 and 4.3): chart letters through the OpenPMS API, which writes the file and the row together: a new letter, a new
// version with each save in the word processor, the properties with the signature, delete, an edit found on this computer, and a file that somebody changed outside.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;
using OpenPmsDentalBusiness.Api.SetupLists;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	public static class ChartLetterSaves {
		public const string What="chart letter";
		public const string CodeNotCurrent="not_current";
		private const string _pathName="DocNum";

		#region Content
		///<summary>Files a new letter by the signed-in user. extension: with its dot.</summary>
		public static Document Create(long patNum,byte[] arrayFile,string extension,string description,long provNum,DateTime dateCreated) {
			JsonObject letter=new JsonObject { ["PatNum"]=patNum,["Description"]=description,["ProvNum"]=SetupListCalls.ToKey(provNum),["DateCreated"]=ToText(dateCreated),
				["Extension"]=extension };
			return ToDocument(ImagesCalls.SendFile<ChartLetter>(ApiOperations.CreateChartLetter,"Letter",letter,arrayFile,Guid.NewGuid()).Value!);
		}

		///<summary>Files the letter's next version: null when the current one has the same content. Refused with CodeNotCurrent when somebody else saved a version or deleted the
		///letter meanwhile. The same edit of the same version sent again, after an answer that never came, is answered with the version that was made.</summary>
		public static Document? SaveNewVersion(long docNum,byte[] arrayFile) {
			ChartLetter chartLetter=ImagesCalls.SendFile<ChartLetter>(ApiOperations.SaveChartLetterVersion,"Version",new JsonObject(),arrayFile,MakeFileKey("version",docNum,arrayFile),
				ImagesCalls.Path(_pathName,docNum)).Value!;
			return chartLetter.DocNum==docNum ? null : ToDocument(chartLetter);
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
			if(ToSecond(chartLetterState.DateCreated.DateTime)!=ToSecond(documentOld.DateCreated) || chartLetterState.Description!=(documentOld.Description??"")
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
			return apiException.Message;
		}

		private static DateTime ToSecond(DateTime dateTime) {
			return new DateTime(dateTime.Ticks-dateTime.Ticks%TimeSpan.TicksPerSecond);
		}

		private static string? ToText(DateTime dateTime) {
			return Email.ApiEmail.ToDateTimeOffset(dateTime)?.ToString("yyyy-MM-dd'T'HH:mm:sszzz",CultureInfo.InvariantCulture);
		}

		private static Document ToDocument(ChartLetter chartLetter) {
			return new Document { DocNum=chartLetter.DocNum,PatNum=chartLetter.PatNum,DateCreated=chartLetter.DateCreated.DateTime,Description=chartLetter.Description,
				ProvNum=chartLetter.ProvNum??0,UserNum=chartLetter.UserNum??0,FileName=chartLetter.FileName,ImgType=ImageType.File,DocCategory=0,
				ChartLetterStatus=(byte)(Enum.TryParse(chartLetter.Status,out EnumChartLetterStatus status) ? status : EnumChartLetterStatus.Current),
				ChartLetterHash=chartLetter.ChartLetterHash,Note="",Signature="",RawBase64="",Thumbnail="",ToothNumbers="",ExternalGUID="" };
		}
	}
}
