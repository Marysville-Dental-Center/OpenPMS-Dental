// READS-IMAGES (docs/port-notes/READS-IMAGES.md, part 4; docs/specs/api-reads.md, section 15): a practice's images from a stand-in of the API: the module's list, an image, a mount, the list to choose from,
// the pairs, and the files, over rows that a test makes or reads from its scratch database. What an answer says beside the rows is worked out here by itself, not by the program. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using OpenPmsDentalBusiness.Api;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.Api.Rows;
using B=OpenPmsDentalBusiness;

namespace OpenPmsApi.Tests {
	///<summary>What the API knows of the images of some patients.</summary>
	internal sealed class ImagesFacts {
		public List<B.Patient> Patients=new List<B.Patient>();
		public List<B.Document> Documents=new List<B.Document>();
		public List<B.Mount> Mounts=new List<B.Mount>();
		public List<B.MountItem> MountItems=new List<B.MountItem>();
		public List<B.MountItemGuide> Guides=new List<B.MountItemGuide>();
		public List<B.ImageDraw> Draws=new List<B.ImageDraw>();
		public List<B.DocumentAdjust> Adjusts=new List<B.DocumentAdjust>();
		public List<B.DocumentPair> Pairs=new List<B.DocumentPair>();
		public List<B.PearlRequest> Analyses=new List<B.PearlRequest>();
		///<summary>By DocNum. One that is not here is missing in the file store.</summary>
		public Func<B.Document,byte[]?> FuncGetFile=_ => null;

		private static JsonObject ToJson(ApiRowTable apiRowTable,B.TableBase row) {
			return ApiRowValues.ToJson(apiRowTable,row);
		}

		private static DateTimeOffset? ToTime(DateTime dateTime) {
			return dateTime.Year<1880 ? null : PracticeClock.ToApi(dateTime);
		}

		public JsonObject? ToModule(long patNum,Func<string,string> funcGetSmallVersion) {
			B.Patient? patient=Patients.Find(x => x.PatNum==patNum);
			if(patient==null) {
				return null;
			}
			JsonObject jsonObject=new FamilyFacts { PatNum=patNum,Members=Patients.FindAll(x => x.Guarantor==patient.Guarantor).OrderByDescending(x => x.PatNum==patient.Guarantor).ToList() }.ToAnswer("PatientNote");
			jsonObject.Remove("PatientNote");
			jsonObject.Remove("OtherPatients");
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=jsonObject["Covers"]!.DeepClone() };
			jsonObject["Images"]=ScreenPractice.ToArray(ToRows(patNum,funcGetSmallVersion).Select(ScreenPractice.ToNode));
			return jsonObject;
		}

		public JsonObject? ToChoose(long patNum,string chosenFor,Func<string,string> funcGetSmallVersion) {
			return new JsonObject { ["PatNum"]=patNum,["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(patNum) },
				["Images"]=ScreenPractice.ToArray(ToRows(patNum,funcGetSmallVersion,isAllDocuments:chosenFor=="Medications" || chosenFor=="Claim" || chosenFor=="Procedure",isForClaim:chosenFor=="Claim" || chosenFor=="Procedure").Select(ScreenPractice.ToNode)) };
		}

		private List<ImagesModuleRow> ToRows(long patNum,Func<string,string> funcGetSmallVersion,bool isAllDocuments=false,bool isForClaim=false) {
			List<ImagesModuleRow> listRows=Documents.FindAll(x => x.PatNum==patNum && (isAllDocuments || (x.MountItemNum==0 && x.ChartLetterStatus==0))).Select(x => new ImagesModuleRow {
				DocNum=x.DocNum,DocCategory=x.DocCategory,DateCreated=ToTime(x.DateCreated),Description=x.Description,FileName=x.FileName,ImgType=x.ImgType.ToString(),IsSigned=x.Signature!="",
				MountItemNum=x.MountItemNum==0 ? (long?)null : x.MountItemNum,ToothNumbers=isForClaim && x.ToothNumbers=="" ? MountItems.Find(y => y.MountItemNum==x.MountItemNum)?.ToothNumbers??"" : x.ToothNumbers,HasSmallPicture=funcGetSmallVersion("D"+x.DocNum)!="",SmallPictureVersion=funcGetSmallVersion("D"+x.DocNum),
			}).ToList();
			if(!isAllDocuments || isForClaim) {
				listRows.AddRange(Mounts.FindAll(x => x.PatNum==patNum).Select(x => new ImagesModuleRow { MountNum=x.MountNum,DocCategory=x.DocCategory,DateCreated=ToTime(x.DateCreated),
					Description=x.Description,HasSmallPicture=funcGetSmallVersion("M"+x.MountNum)!="",SmallPictureVersion=funcGetSmallVersion("M"+x.MountNum) }));
			}
			return listRows.OrderByDescending(x => x.DocNum??x.MountNum).ToList();//the program sorts them itself
		}

		///<summary>isChosenFor: for somebody who need not have the Images module: without what was written about it.</summary>
		private JsonObject ToShown(B.Document document,bool isChosenFor) {
			JsonObject jsonObjectDocument=ToJson(FormTables.Get<B.Document>(),document);
			jsonObjectDocument.Remove("RawBase64");
			jsonObjectDocument.Remove("Thumbnail");
			jsonObjectDocument.Remove("OcrResponseData");
			if(isChosenFor) {
				new[] { "Note","Signature","SigIsTopaz" }.ToList().ForEach(x => jsonObjectDocument.Remove(x));
			}
			B.DocumentAdjust? documentAdjust=Adjusts.Find(x => x.DocNum==document.DocNum);
			JsonObject jsonObject=new JsonObject { ["Document"]=jsonObjectDocument,["IsNoteFile"]=false,["ETag"]="",
				["Adjustments"]=documentAdjust==null ? null : ScreenPractice.ToNode(new ApiDocumentAdjust { DocNum=documentAdjust.DocNum,DocumentAdjustNum=documentAdjust.DocumentAdjustNum,Gamma=(decimal)documentAdjust.Gamma,
					Sharpen=documentAdjust.Sharpen,Smooth=documentAdjust.Smooth.ToString(),IsAutoContrast=documentAdjust.IsAutoContrast,IsInverted=documentAdjust.IsInverted,TrimStartMs=documentAdjust.TrimStartMs,
					TrimEndMs=documentAdjust.TrimEndMs }) };
			B.DocumentPair? documentPair=Pairs.Find(x => x.DocNumOriginal==document.DocNum || x.DocNumDisplay==document.DocNum);
			B.PearlRequest? pearlRequest=Analyses.Find(x => x.DocNum==document.DocNum);
			if(!isChosenFor && documentPair!=null) {
				bool isOriginal=documentPair.DocNumOriginal==document.DocNum;
				long docNumOther=isOriginal ? documentPair.DocNumDisplay : documentPair.DocNumOriginal;
				jsonObject["Pair"]=new JsonObject { ["DocNum"]=docNumOther,["Is"]=isOriginal ? "Display" : "Original",["IsGone"]=Documents.Find(x => x.DocNum==docNumOther)?.PatNum!=document.PatNum };
			}
			if(!isChosenFor && pearlRequest!=null) {
				jsonObject["Analysis"]=ScreenPractice.ToNode(new DocumentViewAnalysis { Status=pearlRequest.RequestStatus.ToString(),DateTSent=ToTime(pearlRequest.DateTSent),DateTChecked=ToTime(pearlRequest.DateTChecked) });
			}
			jsonObject["ETag"]=FakeSetupListsApi.ETagOf(jsonObject);
			return jsonObject;
		}

		private JsonArray ToDrawings(Func<B.ImageDraw,bool> func) {
			return ScreenPractice.ToArray(Draws.Where(func).OrderByDescending(x => x.ImageDrawNum).Select(x => ToJson(ApiRowTables.Get<B.ImageDraw>(),x)));
		}

		public JsonObject? ToDocumentView(long docNum,bool isChosenFor) {
			B.Document? document=Documents.Find(x => x.DocNum==docNum);
			if(document==null) {
				return null;
			}
			JsonObject jsonObject=ToShown(document,isChosenFor);
			jsonObject["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(document.PatNum) };
			jsonObject["Drawings"]=ToDrawings(x => x.DocNum==docNum);
			B.MountItem? mountItem=MountItems.Find(x => x.MountItemNum==document.MountItemNum);
			B.Mount? mount=mountItem==null ? null : Mounts.Find(x => x.MountNum==mountItem.MountNum);
			jsonObject["Place"]=mount==null || isChosenFor ? null : new JsonObject { ["Description"]=mount.Description,["ItemOrder"]=Math.Max(0,mountItem!.ItemOrder),["MountItemNum"]=mountItem.MountItemNum,
				["MountNum"]=mount.MountNum };
			return jsonObject;
		}

		public JsonObject? ToMountView(long mountNum,bool isChosenFor) {
			B.Mount? mount=Mounts.Find(x => x.MountNum==mountNum);
			if(mount==null) {
				return null;
			}
			List<B.MountItem> listMountItems=MountItems.FindAll(x => x.MountNum==mountNum).OrderBy(x => x.ItemOrder).ToList();
			HashSet<long> hashSetItems=listMountItems.Select(x => x.MountItemNum).ToHashSet();
			JsonObject jsonObjectMount=ToJson(FormTables.Get<B.Mount>(),mount);
			if(isChosenFor) {
				jsonObjectMount["Note"]="";
			}
			return new JsonObject {
				["Covers"]=new JsonObject { ["PatNums"]=new JsonArray(mount.PatNum) },["Mount"]=jsonObjectMount,["ETag"]=FakeSetupListsApi.ETagOf(jsonObjectMount),
				["Items"]=ScreenPractice.ToArray(listMountItems.Select(x => ToJson(FormTables.Get<B.MountItem>(),x))),
				["Guides"]=ScreenPractice.ToArray(Guides.FindAll(x => hashSetItems.Contains(x.MountItemNum)).Select(x => ScreenPractice.ToNode(new ApiMountItemGuide { MountItemGuideNum=x.MountItemGuideNum,
					MountItemNum=x.MountItemNum,GuideLabel=x.GuideLabel,IsMirror=x.IsMirror,SlotKind=x.SlotKind.ToString() }))),
				["Documents"]=ScreenPractice.ToArray(Documents.FindAll(x => x.MountItemNum>0 && hashSetItems.Contains(x.MountItemNum)).Select(x => ToShown(x,isChosenFor))),
				["Drawings"]=ToDrawings(x => x.MountNum==mountNum),
			};
		}

		public JsonObject ToPairs(List<long> listDocNums) {
			return new JsonObject { ["Items"]=ScreenPractice.ToArray(Pairs.FindAll(x => listDocNums.Contains(x.DocNumOriginal) || listDocNums.Contains(x.DocNumDisplay)).Select(x => ScreenPractice.ToNode(new ApiDocumentPair {
				DocumentPairNum=x.DocumentPairNum,DocNumOriginal=x.DocNumOriginal,DocNumDisplay=x.DocNumDisplay,CaptureId=x.CaptureId,Rendering=x.Rendering,Adjustments=x.Adjustments,DateTCreated=ToTime(x.DateTCreated) }))),
				["Next"]=null,["ServerDateTime"]="2026-12-28T12:00:00Z" };
		}
	}

	///<summary>The stand-in. The rows are asked for with each question, so what a test changes in its database is in the next answer.</summary>
	internal sealed class ImagesPractice:ScreenPractice {
		public const string ROOT="/api/v1/";
		private static readonly Regex _regexScreen=new Regex("^"+ROOT+@"(imagesmodules/(?<module>\d+)|documents/(?<document>\d+)/View|mounts/(?<mount>\d+)/View|patients/(?<choose>\d+)/ImagesToChoose|(?<pairs>documentpairs))$",
			RegexOptions.CultureInvariant);
		private static readonly Regex _regexFile=new Regex("^"+ROOT+@"(?<kind>documents|mounts)/(?<key>\d+)/(?<what>File|Thumbnail)$",RegexOptions.CultureInvariant);
		public Func<ImagesFacts> FuncGetFacts;
		private static readonly Regex _regexRecord=new Regex("^"+ROOT+@"documents/(?<key>\d+)$",RegexOptions.CultureInvariant);
		private readonly FakeApiServer _fakeApiServer;
		///<summary>A save of an image's record: the test stores it, as the API would. Null: nothing can be saved.</summary>
		public Action<B.Document,JsonObject>? ActionSave;
		///<summary>"D" or "M" and the number.</summary>
		public readonly ConcurrentDictionary<string,byte[]> DictSmall=new ConcurrentDictionary<string,byte[]>();
		///<summary>While set, the files wait for it.</summary>
		public volatile ManualResetEventSlim? HoldFiles;
		///<summary>Of the problem in place of each file, 0 for none.</summary>
		public volatile int StatusFile;
		public volatile string CodeFile="";

		public ImagesPractice(FakeApiServer fakeApiServer,Func<ImagesFacts> funcGetFacts):base(fakeApiServer) {
			FuncGetFacts=funcGetFacts;
			_fakeApiServer=fakeApiServer;
			Func<RecordedRequest,FakeRawAnswer?>? funcScreens=fakeApiServer.FuncRaw;
			fakeApiServer.FuncRaw=x => AnswerFile(x)??AnswerRecord(x)??funcScreens!(x);
		}

		protected override bool IsOfScreen(string path) {
			return _regexScreen.IsMatch(path);
		}

		///<summary>The version of the file's own answer; "" when there is none.</summary>
		public string GetSmallVersion(string key) {
			return DictSmall.TryGetValue(key,out byte[]? bytes) ? "\"f"+GetVersion(bytes)+"\"" : "";
		}

		private static string GetVersion(byte[] bytes) {
			return Convert.ToHexString(SHA256.HashData(bytes)).Substring(0,16);
		}

		private static long ToNumber(string text) {
			return long.Parse(text,CultureInfo.InvariantCulture);
		}

		protected override JsonObject? Make(string path,Dictionary<string,string> dictQuery,JsonObject? jsonObjectSaved) {
			ImagesFacts imagesFacts=FuncGetFacts();
			if(path=="") {//inside a save
				return dictQuery.TryGetValue("DocNum",out string? docNum) ? imagesFacts.ToDocumentView(ToNumber(docNum),false) : dictQuery.TryGetValue("MountNum",out string? mountNum)
					? imagesFacts.ToMountView(ToNumber(mountNum),false) : imagesFacts.ToModule(ToNumber(dictQuery["PatNum"]),GetSmallVersion);
			}
			GroupCollection groups=_regexScreen.Match(path).Groups;
			bool isChosenFor=dictQuery.TryGetValue("For",out string? chosenFor);
			if(groups["module"].Success) {
				return imagesFacts.ToModule(ToNumber(groups["module"].Value),GetSmallVersion);
			}
			if(groups["choose"].Success) {
				return imagesFacts.ToChoose(ToNumber(groups["choose"].Value),chosenFor!,GetSmallVersion);
			}
			if(groups["pairs"].Success) {
				return imagesFacts.ToPairs(dictQuery["DocNums"].Split(',').Select(ToNumber).ToList());
			}
			if(groups["document"].Success) {
				long docNumAsked=ToNumber(groups["document"].Value);
				return !isChosenFor || IsOfPatient(imagesFacts,docNumAsked,0,dictQuery) ? imagesFacts.ToDocumentView(docNumAsked,isChosenFor) : null;
			}
			long mountNumAsked=ToNumber(groups["mount"].Value);
			return !isChosenFor || IsOfPatient(imagesFacts,0,mountNumAsked,dictQuery) ? imagesFacts.ToMountView(mountNumAsked,isChosenFor) : null;
		}

		///<summary>What is chosen for something is of the patient it is chosen for.</summary>
		private static bool IsOfPatient(ImagesFacts imagesFacts,long docNum,long mountNum,Dictionary<string,string> dictQuery) {
			long patNum=ToNumber(dictQuery["PatNum"]);
			return docNum>0 ? imagesFacts.Documents.Exists(x => x.DocNum==docNum && x.PatNum==patNum) : imagesFacts.Mounts.Exists(x => x.MountNum==mountNum && x.PatNum==patNum);
		}

		private static FakeRawAnswer MakeProblem(int status,string code) {
			return new FakeRawAnswer { Status=status,ContentType="application/problem+json",
				Body=Encoding.UTF8.GetBytes(new JsonObject { ["type"]="about:blank",["title"]="The file cannot be given.",["status"]=status,["code"]=code }.ToJsonString()) };
		}

		///<summary>The record itself, for a save: read with its version, and changed. The answer of the save has the screen that its header names.</summary>
		private FakeRawAnswer? AnswerRecord(RecordedRequest recordedRequest) {
			Match match=_regexRecord.Match(recordedRequest.PathAndQuery.Split('?')[0]);
			if(!match.Success || (recordedRequest.Method!="GET" && recordedRequest.Method!="PUT")) {
				return null;
			}
			long docNum=ToNumber(match.Groups["key"].Value);
			B.Document? document=FuncGetFacts().Documents.Find(x => x.DocNum==docNum);
			if(document==null) {
				return MakeProblem(404,"");
			}
			JsonObject jsonObject=ApiRowValues.ToJson(FormTables.Get<B.Document>(),document);
			if(recordedRequest.Method=="PUT") {
				if(ActionSave==null) {
					return MakeProblem(503,"");
				}
				ActionSave(document,JsonNode.Parse(recordedRequest.Body)!.AsObject());
				Change();
				jsonObject=ApiRowValues.ToJson(FormTables.Get<B.Document>(),FuncGetFacts().Documents.Find(x => x.DocNum==docNum)!);
				string header=recordedRequest.GetHeader("Openpms-Screen");
				if(header!="") {
					jsonObject["Screen"]=JsonNode.Parse(_fakeApiServer.FuncScreen!(header,recordedRequest,jsonObject.ToJsonString())!);
				}
			}
			return new FakeRawAnswer { Body=Encoding.UTF8.GetBytes(jsonObject.ToJsonString()),
				DictHeaders=new Dictionary<string,string> { ["ETag"]=FakeSetupListsApi.ETagOf(jsonObject),["Openpms-As-Of"]="s1."+Num.ToString(CultureInfo.InvariantCulture) } };
		}

		private FakeRawAnswer? AnswerFile(RecordedRequest recordedRequest) {
			string[] arrayParts=recordedRequest.PathAndQuery.Split('?');
			Match match=_regexFile.Match(arrayParts[0]);
			if(!match.Success) {
				return null;
			}
			long key=ToNumber(match.Groups["key"].Value);
			string keySmall=(match.Groups["kind"].Value=="documents" ? "D" : "M")+key.ToString(CultureInfo.InvariantCulture);
			if(recordedRequest.Method=="PUT") {
				DictSmall[keySmall]=Convert.FromBase64String((string)JsonNode.Parse(recordedRequest.Body)!["Picture"]!);
				return new FakeRawAnswer { Status=204 };
			}
			HoldFiles?.Wait(TimeSpan.FromSeconds(20));
			byte[]? bytes;
			if(match.Groups["what"].Value=="Thumbnail") {
				DictSmall.TryGetValue(keySmall,out bytes);
			}
			else {
				if(StatusFile!=0) {
					return MakeProblem(StatusFile,CodeFile);
				}
				ImagesFacts imagesFacts=FuncGetFacts();
				Dictionary<string,string> dictQuery=ReadQuery(arrayParts.Length>1 ? arrayParts[1] : "");
				B.Document? document=imagesFacts.Documents.Find(x => x.DocNum==key);
				bytes=document==null || (dictQuery.ContainsKey("For") && !IsOfPatient(imagesFacts,key,0,dictQuery)) ? null : imagesFacts.FuncGetFile(document);
			}
			if(bytes==null) {
				return MakeProblem(404,"file_missing");
			}
			string eTag="\"f"+GetVersion(bytes)+"\"";
			bool isUnchanged=recordedRequest.GetHeader("If-None-Match")==eTag;
			return new FakeRawAnswer { Status=isUnchanged ? 304 : 200,ContentType="application/octet-stream",Body=isUnchanged ? Array.Empty<byte>() : bytes,DictHeaders=new Dictionary<string,string> { ["ETag"]=eTag } };
		}

		///<summary>Two patients, 10 and 20, with images X-rays each, without a database.</summary>
		public static ImagesFacts MakeFacts(int images) {
			ImagesFacts imagesFacts=new ImagesFacts { Patients=new List<B.Patient> { PatientsKit.MakePatient(10),PatientsKit.MakePatient(20) } };
			imagesFacts.Patients.ForEach(x => x.Guarantor=x.PatNum);
			byte[] bytes=ImagesDb.MakePicture(40,30,Color.SeaGreen);
			imagesFacts.FuncGetFile=_ => bytes;
			foreach(long patNum in new long[] { 10,20 }) {
				for(int i=1;i<=images;i++) {
					imagesFacts.Documents.Add(new B.Document { DocNum=patNum*100+i,PatNum=patNum,FileName="Sample"+i+".png",Description="Sample "+i,DateCreated=new DateTime(2026,1,1).AddDays(i),ImgType=B.ImageType.Radiograph });
				}
			}
			return imagesFacts;
		}
	}

	///<summary>A patient with something of every kind in the Images module, in a scratch database and an image folder of the test's own.</summary>
	internal sealed class ImagesDb {
		private readonly string _folder;
		public readonly B.Patient Anna;
		public readonly B.Patient Ben;
		public readonly B.Def DefPhotos;
		public readonly B.Def DefXrays;
		///<summary>Hidden after images were put into it.</summary>
		public readonly B.Def DefHidden;
		///<summary>Cropped, turned, mirrored, with its brightness and filters, a line and a text.</summary>
		public readonly B.Document Photo;
		public readonly B.Document Signed;
		public readonly B.Document Old;
		public readonly B.Document Missing;
		public readonly B.Document Text;
		///<summary>The same X-ray twice: Working is in the mount's first slot.</summary>
		public readonly B.Document Original;
		public readonly B.Document Working;
		public readonly B.Document Second;
		public readonly B.Document Unmounted;
		public readonly B.Document Small;
		public readonly B.Mount Mount;
		///<summary>By order: the two slots, the text, the one beside the mount.</summary>
		public readonly List<B.MountItem> MountItems=new List<B.MountItem>();
		public readonly B.Document OfBen;

		///<summary>In the database that is connected now, whose lists are in memory. folder: is made, and removed by the caller.</summary>
		public ImagesDb(string folder) {
			_folder=folder;
			foreach(char letter in "ABCDEFGHIJKLMNOPQRSTUVWXYZ") {
				Directory.CreateDirectory(Path.Combine(folder,letter.ToString()));
			}
			B.Prefs.UpdateString(B.PrefName.DocPath,folder);
			B.Prefs.UpdateBoolNoCache(B.PrefName.EasyNoClinics,true);
			B.DataCore.NonQ("DELETE FROM definition WHERE Category="+(int)B.DefCat.ImageCats+" AND ItemName IN ('Sample photos','Sample X-rays','Old pictures')");//of the tests before
			DefPhotos=AddDef("Sample photos","P",isHidden:false);
			DefXrays=AddDef("Sample X-rays","X",isHidden:false);
			DefHidden=AddDef("Old pictures","",isHidden:true);
			B.Cache.Refresh(B.InvalidType.AllLocal);
			long provNum=B.Crud.ProviderCrud.Insert(new B.Provider { Abbr="DocS",LName="Sample",FName="Dana" });
			Anna=AddPatient("Anna",provNum,0);
			Ben=AddPatient("Ben",provNum,Anna.PatNum);
			Photo=Add(Anna,"photo.png",DefPhotos,B.ImageType.Photo,MakePicture(120,80,Color.SeaGreen),x => { x.Description="Sample photo";x.CropX=10;x.CropY=5;x.CropW=90;x.CropH=60;x.DegreesRotated=90;
				x.IsFlipped=true;x.WindowingMin=20;x.WindowingMax=230;x.ToothNumbers="8,9"; });
			B.DocumentAdjusts.Upsert(new B.DocumentAdjust { DocNum=Photo.DocNum,Gamma=1.4,Sharpen=2,Smooth=B.ImageSmooth.Off,IsInverted=true });
			AddDraw(Photo.DocNum,0,B.ImageDrawType.Line,"5,5;40,30","");
			AddDraw(Photo.DocNum,0,B.ImageDrawType.Text,"10,20","Sample text");
			Signed=Add(Anna,"signed.png",DefPhotos,B.ImageType.Document,MakePicture(100,140,Color.SandyBrown),x => { x.Description="Signed form";x.Note="Sample note"; });
			SetSignature(Signed);
			Old=Add(Anna,"old.png",DefHidden,B.ImageType.Photo,MakePicture(60,60,Color.SteelBlue),x => x.Description="Old one");
			Missing=Add(Anna,"missing.png",DefPhotos,B.ImageType.Photo,null,x => x.Description="Its file is gone");
			Text=Add(Anna,"notes.txt",DefPhotos,B.ImageType.File,Encoding.ASCII.GetBytes("Sample text file"),x => x.Description="A text file");
			Original=Add(Anna,"original.png",DefXrays,B.ImageType.Radiograph,MakePicture(90,70,Color.Gray),x => x.Description="16-bit");
			Mount=new B.Mount { PatNum=Anna.PatNum,DocCategory=DefXrays.DefNum,DateCreated=new DateTime(2026,5,6,9,30,0),Description="Two bitewings",Note="Sample mount note",Width=260,Height=140,ColorBack=Color.Black,
				ColorFore=Color.White,ColorTextBack=Color.Black,ProvNum=provNum };
			Mount.MountNum=B.Crud.MountCrud.Insert(Mount);
			MountItems.Add(AddItem(1,10,10,110,90,""));
			MountItems.Add(AddItem(2,130,10,110,90,""));
			MountItems.Add(AddItem(0,10,110,200,20,"Sample caption"));
			MountItems.Add(AddItem(-1,0,0,110,90,""));
			B.MountItemGuides.Upsert(new B.MountItemGuide { MountItemNum=MountItems[1].MountItemNum,GuideLabel="Right side",IsMirror=true,SlotKind=B.MountSlotKind.Intraoral });
			Working=Add(Anna,"working.png",DefXrays,B.ImageType.Radiograph,MakePicture(90,70,Color.DimGray),x => { x.Description="Bitewing";x.MountItemNum=MountItems[0].MountItemNum; });
			Second=Add(Anna,"second.png",DefXrays,B.ImageType.Radiograph,MakePicture(70,90,Color.LightSlateGray),x => { x.MountItemNum=MountItems[1].MountItemNum;x.WindowingMin=40;x.WindowingMax=200; });
			Unmounted=Add(Anna,"unmounted.png",DefXrays,B.ImageType.Radiograph,MakePicture(80,60,Color.DarkSlateGray),x => x.MountItemNum=MountItems[3].MountItemNum);
			AddDraw(0,Mount.MountNum,B.ImageDrawType.Line,"20,20;200,100","");
			Small=Add(Anna,"small.png",DefXrays,B.ImageType.Radiograph,MakePicture(50,40,Color.Gainsboro),x => x.Description="Sent for analysis");
			B.PearlRequests.Insert(new B.PearlRequest { DocNum=Small.DocNum,RequestId="sample-1",RequestStatus=B.EnumPearlStatus.Received,DateTSent=new DateTime(2026,5,6,10,0,0),DateTChecked=new DateTime(2026,5,6,10,1,0) });
			B.DocumentPairs.Insert(new B.DocumentPair { DocNumOriginal=Original.DocNum,DocNumDisplay=Working.DocNum,CaptureId="sample",Rendering="vendor8-hd",Adjustments="rotate=90;sharpen=2" });
			OfBen=Add(Ben,"ben.png",DefPhotos,B.ImageType.Photo,MakePicture(64,48,Color.Goldenrod),x => x.Description="Sample of Ben");
		}

		private static B.Def AddDef(string name,string itemValue,bool isHidden) {
			B.Def def=new B.Def { Category=B.DefCat.ImageCats,ItemName=name,ItemValue=itemValue,IsHidden=isHidden,ItemOrder=500 };
			def.DefNum=B.Crud.DefCrud.Insert(def);
			return def;
		}

		private static B.Patient AddPatient(string fName,long provNum,long guarantor) {
			B.Patient patient=new B.Patient { LName="Sampleton",FName=fName,PatStatus=B.PatientStatus.Patient,PriProv=provNum,Birthdate=new DateTime(1984,10,12),ImageFolder="Sampleton"+fName,Guarantor=guarantor };
			patient.PatNum=B.Crud.PatientCrud.Insert(patient);
			if(guarantor==0) {
				patient.Guarantor=patient.PatNum;
				B.Crud.PatientCrud.Update(patient);
			}
			return patient;
		}

		///<summary>With a corner in another color, so that a turned or mirrored one is not the same.</summary>
		public static byte[] MakePicture(int width,int height,Color color) {
			using Bitmap bitmap=new Bitmap(width,height);
			using(Graphics g=Graphics.FromImage(bitmap)) {
				g.Clear(color);
				g.FillRectangle(Brushes.White,0,0,width/4,height/4);
				g.FillEllipse(Brushes.DarkRed,width/2,height/2,width/3,height/4);
			}
			using MemoryStream memoryStream=new MemoryStream();
			bitmap.Save(memoryStream,ImageFormat.Png);
			return memoryStream.ToArray();
		}

		public string GetFolder(B.Patient patient) {
			return Path.Combine(_folder,patient.ImageFolder.Substring(0,1).ToUpperInvariant(),patient.ImageFolder);
		}

		///<summary>bytes: null for a file that is missing.</summary>
		public B.Document Add(B.Patient patient,string fileName,B.Def def,B.ImageType imageType,byte[]? bytes,Action<B.Document>? action=null) {
			string folder=GetFolder(patient);
			Directory.CreateDirectory(folder);
			if(bytes!=null) {
				File.WriteAllBytes(Path.Combine(folder,fileName),bytes);
			}
			B.Document document=new B.Document { PatNum=patient.PatNum,DocCategory=def.DefNum,FileName=fileName,ImgType=imageType,DateCreated=new DateTime(2026,5,6,9,30,0),Description="",Note="",Signature="",ToothNumbers="",
				RawBase64="",Thumbnail="",ExternalGUID="",OcrResponseData="" };
			action?.Invoke(document);
			document.DocNum=B.Crud.DocumentCrud.Insert(document);
			return B.Documents.GetByNum(document.DocNum);
		}

		private B.MountItem AddItem(int itemOrder,int xpos,int ypos,int width,int height,string text) {
			B.MountItem mountItem=new B.MountItem { MountNum=Mount.MountNum,ItemOrder=itemOrder,Xpos=xpos,Ypos=ypos,Width=width,Height=height,TextShowing=text,ToothNumbers="",FontSize=text=="" ? 0 : 10 };
			mountItem.MountItemNum=B.Crud.MountItemCrud.Insert(mountItem);
			return mountItem;
		}

		public static long AddDraw(long docNum,long mountNum,B.ImageDrawType imageDrawType,string segment,string text) {
			return B.Crud.ImageDrawCrud.Insert(new B.ImageDraw { DocNum=docNum,MountNum=mountNum,DrawType=imageDrawType,DrawingSegment=segment,DrawText=text,ColorDraw=Color.Red,ColorBack=Color.Transparent,FontSize=10,Details="" });
		}

		///<summary>A signature that was made for another text: it is there, and it is not valid.</summary>
		private static void SetSignature(B.Document document) {
			document.Signature="AAAABBBB";
			B.Crud.DocumentCrud.Update(document);
		}

		///<summary>As the database and the folder have it now. For a thread of the stand-in too.</summary>
		public ImagesFacts Read() {
			return new ImagesFacts {
				Patients=B.Crud.PatientCrud.SelectMany("SELECT * FROM patient"),
				Documents=B.Crud.DocumentCrud.SelectMany("SELECT * FROM document"),
				Mounts=B.Crud.MountCrud.SelectMany("SELECT * FROM mount"),
				MountItems=B.Crud.MountItemCrud.SelectMany("SELECT * FROM mountitem"),
				Guides=B.Crud.MountItemGuideCrud.SelectMany("SELECT * FROM mountitemguide"),
				Draws=B.Crud.ImageDrawCrud.SelectMany("SELECT * FROM imagedraw"),
				Adjusts=B.Crud.DocumentAdjustCrud.SelectMany("SELECT * FROM documentadjust"),
				Pairs=B.Crud.DocumentPairCrud.SelectMany("SELECT * FROM documentpair"),
				Analyses=B.Crud.PearlRequestCrud.SelectMany("SELECT * FROM pearlrequest"),
				FuncGetFile=x => {
					string path=Path.Combine(GetFolder(x.PatNum==Ben.PatNum ? Ben : Anna),x.FileName);
					return File.Exists(path) ? File.ReadAllBytes(path) : null;
				},
			};
		}
	}
}
