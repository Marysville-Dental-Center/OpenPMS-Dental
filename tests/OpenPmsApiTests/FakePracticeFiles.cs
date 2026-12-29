// READS-FILES (docs/specs/api-practice-files.md): the stand-in's store of the practice's own files: listPracticeFiles, getPracticeFile with its versions, and uploadPracticeFile, as the specification
// has them. In memory, synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.WebUtilities;
using OpenPmsDentalBusiness.Api.ImagesArea;

namespace OpenPmsApi.Tests {
	///<summary>Give its Answer to FakeApiServer.FuncRaw.</summary>
	public sealed class FakePracticeFiles {
		private static readonly string[] _arrayTemplates={ ".docx",".docm",".dotx",".dotm",".doc",".dot",".rtf",".odt" };
		///<summary>By "folder/name"; a clinic's own picture by "SheetImages/5/name".</summary>
		public Dictionary<string,byte[]> Files { get; }=new Dictionary<string,byte[]>(StringComparer.Ordinal);
		///<summary>When set, every call for that folder ("" for all) is refused with this 409.</summary>
		public (string folder,string code) Refused { get; set; }=("","");
		///<summary>When set, every call is refused with this status.</summary>
		public (int status,string code) Broken { get; set; }
		public long MaxFileBytes { get; set; }=1000*1000;
		public bool? AcceptsFiles { get; set; }=true;
		///<summary>Null: left out, as just after the server's start.</summary>
		public bool? IsAvailable { get; set; }=true;
		///<summary>When set, the state of the store is refused with this status.</summary>
		public int StatusStore { get; set; }
		///<summary>"list Wiki", "get Wiki/a.png", "get Wiki/a.png unchanged", "put Wiki/a.png".</summary>
		public List<string> ListCalls { get; }=new List<string>();

		public FakeRawAnswer? Answer(RecordedRequest recordedRequest) {
			Uri uri=new Uri("https://api.example.com"+recordedRequest.PathAndQuery);
			string path=uri.AbsolutePath.Substring("/api/v1".Length);
			if(path=="/documents/Store") {
				if(StatusStore>0) {
					return Refuse(StatusStore,StatusStore==403 ? "permission_denied" : "internal");
				}
				JsonObject jsonObjectStore=new JsonObject { ["Kind"]="Folder",["MaxFileBytes"]=MaxFileBytes };
				if(AcceptsFiles!=null) {
					jsonObjectStore["AcceptsFiles"]=AcceptsFiles.Value;
				}
				if(IsAvailable!=null) {
					jsonObjectStore["IsAvailable"]=IsAvailable.Value;
				}
				return Json(200,jsonObjectStore);
			}
			if(!path.StartsWith("/practicefiles",StringComparison.Ordinal)) {
				return null;
			}
			lock(ListCalls) {
				Dictionary<string,Microsoft.Extensions.Primitives.StringValues> dictQuery=QueryHelpers.ParseQuery(uri.Query);
				JsonObject? about=null;
				byte[] arrayFile=Array.Empty<byte>();
				if(path=="/practicefiles/Files") {
					Dictionary<string,(string contentType,byte[] bytes)> dictParts=FakeCommApi.ParseMultipart(recordedRequest.GetHeader("Content-Type"),recordedRequest.BodyBytes);
					about=JsonNode.Parse(Encoding.UTF8.GetString(dictParts["About"].bytes))!.AsObject();
					arrayFile=dictParts["File"].bytes;
				}
				string folder=about==null ? dictQuery["Folder"].ToString() : about["Folder"]!.GetValue<string>();
				if(Broken.status>0) {
					return Refuse(Broken.status,Broken.code);
				}
				if(Refused.code!="" && (Refused.folder=="" || Refused.folder==folder)) {
					ListCalls.Add("refused "+folder);
					return Refuse(409,Refused.code);
				}
				if(about!=null) {
					return Put(folder,about,arrayFile);
				}
				if(path=="/practicefiles") {
					ListCalls.Add("list "+folder);
					string prefix=folder+"/";
					return Json(200,new JsonObject { ["Items"]=new JsonArray(Files.Where(x => x.Key.StartsWith(prefix,StringComparison.Ordinal) && !x.Key.Substring(prefix.Length).Contains('/'))
						.Select(x => (JsonNode)new JsonObject { ["Name"]=x.Key.Substring(prefix.Length),["Size"]=x.Value.Length,["ModifiedAt"]=null }).ToArray()) });
				}
				string name=dictQuery["Name"].ToString();
				string key=folder+"/"+name;
				if(dictQuery.TryGetValue("ClinicNum",out Microsoft.Extensions.Primitives.StringValues clinicNum) && Files.ContainsKey(folder+"/"+clinicNum+"/"+name)) {
					key=folder+"/"+clinicNum+"/"+name;
				}
				if(!Files.TryGetValue(key,out byte[]? arrayBytes)) {
					ListCalls.Add("get "+key+" missing");
					return Refuse(404,"file_missing");
				}
				string eTag="\""+PracticeFiles.GetSha256(arrayBytes).Substring(0,16)+"\"";
				bool isUnchanged=recordedRequest.GetHeader("If-None-Match")==eTag;
				ListCalls.Add("get "+key+(isUnchanged ? " unchanged" : ""));
				return new FakeRawAnswer { Status=isUnchanged ? 304 : 200,ContentType="application/octet-stream",Body=isUnchanged ? Array.Empty<byte>() : arrayBytes,
					DictHeaders=new Dictionary<string,string> { { "ETag",eTag } } };
			}
		}

		private FakeRawAnswer Put(string folder,JsonObject about,byte[] arrayFile) {
			string name=about["Name"]!.GetValue<string>();
			string key=folder+"/"+name;
			ListCalls.Add("put "+key);
			List<string> listUnknown=about.Select(x => x.Key).Except(new[] { "Folder","Name","Sha256","Replaces" }).ToList();
			if(listUnknown.Count>0 || (about["Replaces"]!=null && folder!="LetterTemplates")) {
				return Refuse(400,"validation_failed");
			}
			if(about["Sha256"]!.GetValue<string>()!=PracticeFiles.GetSha256(arrayFile)) {
				return Refuse(422,"hash_mismatch");
			}
			if(folder=="LetterTemplates" ? !_arrayTemplates.Contains(Path.GetExtension(name).ToLowerInvariant()) : !OpenPmsDentalBusiness.ImageHelper.HasImageExtension(name)) {
				return Refuse(422,"not_this_type");
			}
			if(about["Replaces"]!=null) {
				if(!Files.TryGetValue(key,out byte[]? arrayStored) || PracticeFiles.GetSha256(arrayStored)!=about["Replaces"]!.GetValue<string>()) {
					return Refuse(409,"file_changed");
				}
			}
			else if(Files.TryGetValue(key,out byte[]? arrayStored) && !arrayStored.SequenceEqual(arrayFile)) {
				return Refuse(409,"name_in_use");
			}
			Files[key]=arrayFile;
			return Json(200,new JsonObject { ["Name"]=name,["Size"]=arrayFile.Length,["ModifiedAt"]=null });
		}

		private static FakeRawAnswer Json(int status,JsonObject jsonObject) {
			return new FakeRawAnswer { Status=status,Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()) };
		}

		private static FakeRawAnswer Refuse(int status,string code) {
			return new FakeRawAnswer { Status=status,ContentType="application/problem+json",Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="https://api.example.com/problems/"+code,
				["title"]="The API's title.",["status"]=status,["code"]=code,["instance"]="req-files-1" }.ToJsonString()) };
		}

		///<summary>A picture of one colour.</summary>
		public static byte[] MakePicture(Color color,int width=40,int height=30,ImageFormat? imageFormat=null) {
			using Bitmap bitmap=new Bitmap(width,height);
			bitmap.SetResolution(96,96);
			using(Graphics graphics=Graphics.FromImage(bitmap)) {
				graphics.Clear(color);
			}
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,imageFormat??ImageFormat.Png);
			return memoryStream.ToArray();
		}
	}
}
