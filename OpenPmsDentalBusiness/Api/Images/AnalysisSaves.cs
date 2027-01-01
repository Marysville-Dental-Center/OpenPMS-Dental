// MA-ROUTE-IMAGES (docs/specs/api-images-forms.md, 3.7 and 4.4): how far an image's analysis is, and what the service found, through the OpenPMS API: the findings with the
// status in one save, in the image's own pixels. The API puts them where the image is at that moment, also when it was moved or turned since it was sent.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;
using OpenPmsDentalBusiness.Api.Rows;

namespace OpenPmsDentalBusiness.Api.ImagesArea {
	///<summary>Each throws ApiException, with nothing changed, unless the answer was lost.</summary>
	public static class AnalysisSaves {
		public const string What="image analysis";
		///<summary>How often a save is made again because the image was changed between its read and its save. What it says of the request is right all the same: the API compares
		///RequestId.</summary>
		private const int _countTries=4;

		///<summary>listFindings: with Received only, drawings whose points are in the image's own pixels, before crop, flip and rotation. sizeImage: the image's own size, given to
		///the API when it needs it to put the findings where the image is and cannot read it from the file; the save is then sent again.</summary>
		public static void Save(PearlRequest pearlRequest,EnumPearlStatus pearlStatus,List<ImageDraw>? listFindings=null,Size sizeImage=default) {
			JsonObject body=new JsonObject { ["RequestId"]=pearlRequest.RequestId,["Status"]=pearlStatus.ToString() };
			if(pearlStatus==EnumPearlStatus.Received) {
				body["Findings"]=new JsonArray((listFindings??new List<ImageDraw>()).Select(x => (JsonNode?)ToFinding(x)).ToArray());
			}
			bool isSizeGiven=false;
			for(int i=1;;i++) {
				string eTag=ImagesCalls.ReadWhole(ApiOperations.GetImageAnalysis,nameof(Document.DocNum),pearlRequest.DocNum).eTag;
				try {
					ImagesCalls.Save<JsonObject>(new object(),ApiOperations.SaveImageAnalysis,body,ImagesCalls.Path(nameof(Document.DocNum),pearlRequest.DocNum),eTag,What);
					return;
				}
				catch(ApiPreconditionFailedException) when(i<_countTries) {
				}
				catch(ApiException ex) when(ex.Code=="image_size_required" && !sizeImage.IsEmpty && !isSizeGiven) {
					DocumentSaves.PrepareSize(pearlRequest.DocNum,sizeImage);
					isSizeGiven=true;
				}
			}
		}

		///<summary>The image's request as it is now, with its RequestId: the service is asked for its findings by that, and each save names it. What the screen reads of an image has only the status.
		///Null when the image was never sent, or is gone.</summary>
		public static PearlRequest? GetRequest(long docNum) {
			JsonObject answer;
			try {
				answer=ImagesCalls.ReadWhole(ApiOperations.GetImageAnalysis,nameof(Document.DocNum),docNum).answer;
			}
			catch(ApiException ex) when(ex.Status==404) {
				return null;
			}
			string? requestId=(string?)answer["RequestId"];
			if(requestId==null) {
				return null;
			}
			if(!Enum.TryParse((string?)answer["Status"],out EnumPearlStatus pearlStatus)) {
				throw ApiRowValues.MakeInvalidAnswer(ApiOperations.GetImageAnalysis.OperationId,"Status");
			}
			return new PearlRequest { DocNum=docNum,RequestId=requestId,RequestStatus=pearlStatus,DateTSent=ReadTime(answer["DateTSent"]),DateTChecked=ReadTime(answer["DateTChecked"]) };
		}

		private static DateTime ReadTime(JsonNode? jsonNode) {
			return DateTimeOffset.TryParse((string?)jsonNode,CultureInfo.InvariantCulture,DateTimeStyles.None,out DateTimeOffset dateTimeOffset) ? PracticeClock.FromApi(dateTimeOffset) : DateTime.MinValue;
		}

		///<summary>The status as it is now. A request nobody has waited for in 10 minutes is TimedOut, so the image can be sent again after the program that waited was closed.
		///</summary>
		public static EnumPearlStatus GetStatus(PearlRequest pearlRequest) {
			JsonObject answer=ImagesCalls.ReadWhole(ApiOperations.GetImageAnalysis,nameof(Document.DocNum),pearlRequest.DocNum).answer;
			return Enum.TryParse((string?)answer["Status"],out EnumPearlStatus pearlStatus) ? pearlStatus : pearlRequest.RequestStatus;
		}

		///<summary>The findings and the request; a person's drawings stay.</summary>
		public static void Delete(long docNum) {
			ImagesCalls.DeleteWhole(ApiOperations.GetImageAnalysis,ApiOperations.DeleteImageAnalysis,nameof(Document.DocNum),docNum,What);
		}

		private static JsonObject ToFinding(ImageDraw imageDraw) {
			JsonObject row=ApiRowValues.ToJson(ApiRowTables.Get(typeof(ImageDraw)),imageDraw);
			JsonObject finding=new JsonObject { ["DrawType"]=imageDraw.DrawType.ToString(),["Layer"]=(int)imageDraw.PearlLayer,["Details"]=imageDraw.Details??"" };
			foreach(string field in new[] { "ColorDraw","ColorBack","DrawingSegment","DrawText","FontSize" }) {
				if(row[field]!=null) {
					finding[field]=row[field]!.DeepClone();
				}
			}
			return finding;
		}
	}
}
