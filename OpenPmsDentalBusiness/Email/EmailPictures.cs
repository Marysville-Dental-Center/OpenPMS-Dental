// The pictures of an e-mail that is sent: only those of the e-mail pictures' folder (EmailImages), and the copies cloud storage gives in the program's temp
// folder (docs/port-notes/EMAIL-PICTURES.md). EmailMessages.SendEmail asks here before every send, through the OpenPMS API or not.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Text.RegularExpressions;
using CodeBase;
using OpenPmsDentalBusiness.Api.ImagesArea;
using OpenPmsDentalBusiness.FileIO;

namespace OpenPmsDentalBusiness {
	///<summary>What the src of an img tag names decides what happens to it. A name, also one with folders of its own (sub\logo.png), is the picture of that name in the
	///folder, or the picture of its last part when that one isn't there, or stays as it is written. The full path of a file in the folder is that picture too:
	///TranslateToXhtml writes it for the preview. A web address, data: and cid: stay as they are written, and are never fetched. Any other path stops the send; only its
	///text is read, the disk is never asked about it.</summary>
	public static class EmailPictures {
		///<summary>The tag from its start to the end of its src, whose value is in quotation marks, in apostrophes or bare. Never reaches into the next img tag.</summary>
		private static readonly Regex _regexImg=new Regex(@"<img\b(?:(?!<img\b).)*?(?<![\w-])src\s*=\s*(?<attr>""(?<src>[^""]*)""|'(?<src>[^']*)'|(?<src>[^\s""'>]+))",
			RegexOptions.IgnoreCase|RegexOptions.Singleline);
		///<summary>http:, https:, data:, cid: and the like. One letter before the colon is a drive.</summary>
		private static readonly Regex _regexScheme=new Regex(@"^(?!file:)[a-z][a-z0-9+.-]+:",RegexOptions.IgnoreCase);

		///<summary>The folder in the temp folder that holds one copy, and the name of the picture in it.</summary>
		private static readonly Regex _regexTempCopy=new Regex(@"^EmailPicture-[0-9a-f]{32}\\(?<name>.+)$");

		private enum Kind {
			///<summary>Not a file of ours: the tag is left alone.</summary>
			AsWritten,
			///<summary>A name below the e-mail pictures' folder, or the full path of one.</summary>
			Picture,
			///<summary>A file in the program's temp folder: a copy from cloud storage (MakeTempCopy), or one directly in it.</summary>
			Temp,
			Elsewhere,
		}

		///<summary>What the sender reads when the message is not sent. fileName is a name, never a path.</summary>
		public static string GetTextNotSent(string fileName) {
			return Lans.g("EmailMessages","A picture in this message is not in the e-mail pictures")+": "+fileName+". "
				+Lans.g("EmailMessages","Insert it with the picture button.");
		}

		///<summary>Throws an ODException that a person can read when the message has a picture that is not sent (GetTextNotSent). A message without HTML has no pictures.</summary>
		public static void Check(EmailMessage emailMessage) {
			string? fileName=GetSources(emailMessage).Select(x => Read(x)).Where(x => x.kind==Kind.Elsewhere).Select(x => x.name).FirstOrDefault();
			if(fileName!=null) {
				throw new ODException(GetTextNotSent(fileName));
			}
		}

		///<summary>The pictures of the message, by name, that are not in the folder: they are sent as they are written, and the reader sees none.</summary>
		public static List<string> GetNotFound(EmailMessage emailMessage) {
			return GetSources(emailMessage).Select(x => Read(x)).Where(x => x.kind==Kind.Picture && !IsThere(x.path))
				.Select(x => x.name).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
		}

		///<summary>Each picture of the html gets the src that funcGetSrc gives for its local file; one that is not found keeps its own. In cloud storage the file is a
		///copy in the temp folder. Throws as Check does.</summary>
		public static string ReplaceSources(string html,Func<string,string> funcGetSrc) {
			Dictionary<string,string?> dictSources=new Dictionary<string,string?>(StringComparer.OrdinalIgnoreCase);//a picture that is there twice is one file
			return ReplaceSources(html,(kind,name,path) => {
				if(kind==Kind.Elsewhere) {
					throw new ODException(GetTextNotSent(name));
				}
				if(!dictSources.TryGetValue(path,out string? src)) {
					string? pathLocal=kind==Kind.Temp ? (File.Exists(path) ? path : null) : GetLocalPath(path);
					src=pathLocal==null ? null : funcGetSrc(pathLocal);
					dictSources[path]=src;
				}
				return src;
			});
		}

		///<summary>The html as the OpenPMS API gets it, which looks up the pictures of the folder by their name: the full path TranslateToXhtml wrote becomes the name,
		///with the folders it has below the e-mail pictures' folder.</summary>
		public static string ToNames(string html) {
			return ReplaceSources(html,(kind,name,path) => kind switch {
				Kind.Picture => path.Replace('\\','/').Replace("&","&amp;"),
				Kind.Temp => (TryGetNameOfTempCopy(path)??name).Replace('\\','/').Replace("&","&amp;"),
				_ => null,
			});
		}

		private static string ReplaceSources(string html,Func<Kind,string,string,string?> funcGetSrc) {
			return _regexImg.Replace(html,match => {
				(Kind kind,string name,string path)=Read(match.Groups["src"].Value);
				string? src=kind==Kind.AsWritten ? null : funcGetSrc(kind,name,path);
				return src==null ? match.Value : match.Value.Substring(0,match.Groups["attr"].Index-match.Index)+"\""+src+"\"";
			});
		}

		private static List<string> GetSources(EmailMessage emailMessage) {
			if(!EmailMessages.IsHtmlEmail(emailMessage.HtmlType)) {
				return new List<string>();
			}
			string body=emailMessage.BodyText??"";
			string html=body;//raw HTML is the body itself
			if(emailMessage.HtmlType==EmailType.Html) {
				//The body is markup, where "&<" is a character of the text, and HtmlText is what it became.
				html=string.IsNullOrEmpty(emailMessage.HtmlText) ? body.Replace("&<","&lt;") : emailMessage.HtmlText;
			}
			return _regexImg.Matches(html).Select(x => x.Groups["src"].Value).Concat(MarkupEdit.GetImageNames(body)).ToList();
		}

		///<summary>Reads the text of a src only. name is the picture's file name. path is its name below the e-mail pictures' folder for a Picture, the full path for a Temp.</summary>
		private static (Kind kind,string name,string path) Read(string src) {
			src=WebUtility.HtmlDecode(src).Trim();
			if(src=="" || _regexScheme.IsMatch(src)) {
				return (Kind.AsWritten,"","");
			}
			string path=src;
			if(src.StartsWith("file:",StringComparison.OrdinalIgnoreCase) && Uri.TryCreate(src,UriKind.Absolute,out Uri? uri)) {
				path=uri.LocalPath;
			}
			path=path.Replace('/','\\');
			string name=path.Substring(path.LastIndexOfAny(new[] { '\\',':' })+1);
			if(name==path && name.Trim('.',' ')!="" && !PathInside.IsFileName(name)) {
				return (Kind.AsWritten,name,path);//a name Windows keeps for a device is no picture
			}
			string below=GetEmailImagePaths().Select(x => TryGetBelow(x,path)).FirstOrDefault(x => x!=null)??path;
			if(below.Split('\\').All(x => PathInside.IsFileName(x))) {
				return (Kind.Picture,name,below);
			}
			bool isTemp=(TryGetBelow(PrefC.GetTempFolderPath(),path)==name && PathInside.IsFileName(name)) || TryGetNameOfTempCopy(path)!=null;
			return (isTemp ? Kind.Temp : Kind.Elsewhere,name,path);
		}

		///<summary>The name, below the e-mail pictures' folder, of the picture that path is a copy of (MakeTempCopy), or null.</summary>
		private static string? TryGetNameOfTempCopy(string path) {
			Match match=_regexTempCopy.Match(TryGetBelow(PrefC.GetTempFolderPath(),path)??"");
			string name=match.Groups["name"].Value;
			return match.Success && name.Split('\\').All(x => PathInside.IsFileName(x)) ? name : null;
		}

		///<summary>For cloud storage: writes a picture of the e-mail pictures' folder to a folder of its own in the temp folder, where the preview and a send of the program
		///itself find it. The copy keeps the picture's name, which the OpenPMS API gets (ToNames). path is the picture's in cloud storage.</summary>
		public static string MakeTempCopy(string path,byte[] arrayBytes) {
			return MakeTempCopyOf(TryGetBelow(TryGetEmailImagePath(),path.Replace('/','\\'))??Path.GetFileName(path),arrayBytes);
		}

		///<summary>As MakeTempCopy, also for a picture that came through the OpenPMS API. name may have folders of its own.</summary>
		internal static string MakeTempCopyOf(string name,byte[] arrayBytes) {
			string pathTemp=Path.Combine(PrefC.GetTempFolderPath(),"EmailPicture-"+Guid.NewGuid().ToString("N"),name);
			Directory.CreateDirectory(Path.GetDirectoryName(pathTemp)!);
			File.WriteAllBytes(pathTemp,arrayBytes);
			return pathTemp;
		}

		///<summary>What follows folder in path, or null. Compares the text. Path.GetFullPath is no help here: for a short name (a~1) it asks the disk.</summary>
		private static string? TryGetBelow(string? folder,string path) {
			if(string.IsNullOrWhiteSpace(folder)) {
				return null;
			}
			folder=folder.Replace('/','\\').TrimEnd('\\')+"\\";
			return path.StartsWith(folder,StringComparison.OrdinalIgnoreCase) ? path.Substring(folder.Length) : null;
		}

		private static string? TryGetEmailImagePath() {
			return PrefC.AtoZfolderUsed==DataStorageType.InDatabase ? null : ImageStore.GetEmailImagePath();
		}

		///<summary>To read the text of a src. While the OpenPMS API serves the pictures the folder is not opened: an older message can still name one by its full path there.</summary>
		private static IEnumerable<string?> GetEmailImagePaths() {
			return PracticeFiles.IsServed(PracticeFolder.EmailImages) ? PrefC.GetString(PrefName.DocPath).Split(';').Where(x => x.Trim()!="").Select(x => ODFileUtils.CombinePaths(x.Trim(),"EmailImages"))
				: new[] { TryGetEmailImagePath() };
		}

		private static bool IsThere(string name) {
			return MarkupPictures.TryFindForEmail(name,out string? nameFound,out _) ? nameFound!=null : TryGetExistingPath(name)!=null;
		}

		///<summary>The path in the e-mail pictures' folder of the picture of that name, which may have folders of its own, or of the picture directly in the folder that has
		///its last part when the named one isn't there. Null when there is neither.</summary>
		public static string? TryGetExistingPath(string name) {
			string? path=TryGetEmailImagePath()==null ? null : StoredFiles.TryGetMarkupImagePath(name,isEmail:true);
			if(path==null || FileAtoZ.Exists(path)) {
				return path;
			}
			string nameLast=name.Substring(name.LastIndexOfAny(new[] { '\\','/' })+1);
			return nameLast==name || nameLast=="" ? null : TryGetExistingPath(nameLast);
		}

		private static string? GetLocalPath(string name) {
			if(MarkupPictures.TryFindForEmail(name,out string? nameFound,out byte[]? arrayBytes)) {
				return nameFound==null ? null : MakeTempCopyOf(nameFound,arrayBytes!);
			}
			string? path=TryGetExistingPath(name);
			if(path==null || !CloudStorage.IsCloudStorage) {
				return path;
			}
			return MakeTempCopy(path,CloudStorage.Download(Path.GetDirectoryName(path),Path.GetFileName(path)));
		}
	}
}
