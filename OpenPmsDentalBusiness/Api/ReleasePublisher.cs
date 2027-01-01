// UPDATE-API (docs/specs/update-through-api.md, section 6): the update server publishes its build through the OpenPMS API: the archives in parts, then the publish in one step. The service checks the
// order, the signature and both archives, writes the rows, the update history and the audit trail, and finishes a publish that is cut off. ReleasesThroughApi says when.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;

namespace OpenPmsDentalBusiness.Api {
	///<summary>Whether the program publishes releases, replaces the release key and enters refusals through the OpenPMS API. One switch for the three: the service's copy and its audit trail go
	///together.</summary>
	public static class ReleasesThroughApi {
		///<summary>Tests only.</summary>
		public static Func<bool>? FuncIsOnOverride;

		///<summary>With the start without a database (UPDATE-API, section 6): a program without a database has no other way.</summary>
		public static bool IsOn {
			get { return FuncIsOnOverride?.Invoke()??StartWithoutDatabase.IsOn; }
		}

		///<summary>The signed-in person's session: Update Install to publish, Security Admin for the key.</summary>
		internal static ApiSession GetSession() {
			return Rows.ApiRows.FuncGetSessionOverride?.Invoke()??ApiConnection.GetSession();
		}

		///<summary>In place of ForkReleaseParts.ReplaceReleaseKey and its line in the audit trail, which the service writes.</summary>
		public static void ReplaceReleaseKey(ReleaseKeyRow releaseKeyRow) {
			GetSession().Send<ApiEmpty>(new ApiCall(ApiOperations.ReplaceReleaseKey) {
				Body=new SystemReleaseKeyReplace { ReleaseKey=ReleaseSigning.EncodeRow(releaseKeyRow.Serialize()) } });
			ReleaseFromApi.Forget();//the window shows the new key
		}

		private static readonly ApiOperation _apiOperationLogRefusal=new ApiOperation(ApiOperations.LogReleaseRefusal.OperationId,ApiOperations.LogReleaseRefusal.Method,
			ApiOperations.LogReleaseRefusal.PathTemplate,ApiOperations.LogReleaseRefusal.Since,needsToken:false,ApiOperations.LogReleaseRefusal.TakesIdempotencyKey,
			ApiOperations.LogReleaseRefusal.RequiresIfMatch,ApiOperations.LogReleaseRefusal.Permission,ApiOperations.LogReleaseRefusal.TypeRequest,ApiOperations.LogReleaseRefusal.TypeResponse);

		///<summary>The computer's certificate is enough, as a computer updates before anybody has signed in. Never throws: the program goes on whatever the answer is.</summary>
		public static void LogRefusal(string buildId,string code,string compName) {
			try {
				ApiTransport apiTransport=Rows.ApiRows.FuncGetSessionOverride?.Invoke().Transport??ApiConnection.GetTransport();
				apiTransport.Send<ApiEmpty>(new ApiCall(_apiOperationLogRefusal) { IsBackground=true,Body=new SystemReleaseRefusal { BuildId=buildId,Code=code,CompName=compName } });
			}
			catch(ApiException ex) {
				ApiLog.Write("UPDATE-API: the refusal of a release was not entered: "+ex.ToLogLine());
			}
		}
	}

	///<summary>One publish. Built once: an archive made again has other bytes, so a publish that was cut off goes on with the same object (Publish again), with what it built and after the parts that
	///arrived.</summary>
	public sealed class ReleasePublisher {
		///<summary>The specification's: every part but an archive's last.</summary>
		public const int PART_BYTES=8*1024*1024;
		///<summary>The service's Retry-After of a publish_running whose end it doesn't know.</summary>
		private const int SECONDS_UNKNOWN=30;
		private const string MEDIA_FILE="application/octet-stream";
		private static readonly TimeSpan _timeSpanPart=TimeSpan.FromMinutes(5);
		///<summary>The service knew of no release key when the release was made, and refused it at the end, as there is one.</summary>
		public const string KEY_NOT_KNOWN_YET="The server did not know the practice's release key yet, so this release has no signature and was not published. Wait a minute, then publish again. "
			+"The release key stays as it is: do not replace it.";
		///<summary>The service writes all rows and makes its copy meanwhile.</summary>
		private static readonly TimeSpan _timeSpanFinish=TimeSpan.FromMinutes(10);
		private readonly string _folder;
		private readonly ReleaseIdentity _releaseIdentity;
		private readonly string _publishedBy;
		private readonly ReleasePublishSigner? _releasePublishSigner;
		private readonly DateTime? _dateTimeUtc;
		private Prepared? _prepared;
		///<summary>Tests only: a part's size.</summary>
		public int PartBytes { get; set; }=PART_BYTES;

		private sealed class Prepared {
			public Guid PublishKey=Guid.NewGuid();
			public ReleaseManifest Manifest=null!;
			public byte[] ArrayManifest=Array.Empty<byte>();
			///<summary>"" for an unsigned release.</summary>
			public string SignatureBase64="";
			public byte[]? ArrayRuntimeManifest;
			public Archive Program=null!;
			///<summary>Null when the release has no runtime part, or the published one is the same.</summary>
			public Archive? Runtime;
		}

		private sealed class Archive {
			public readonly string Name;
			public readonly byte[] Bytes;
			///<summary>So many bytes from the beginning have arrived.</summary>
			public long Received;

			public Archive(string name,byte[] bytes) {
				Name=name;
				Bytes=bytes;
			}
		}

		public ReleasePublisher(string folder,ReleaseIdentity releaseIdentity,string publishedBy,ReleasePublishSigner? releasePublishSigner,DateTime? dateTimeUtc=null) {
			_folder=folder;
			_releaseIdentity=releaseIdentity;
			_publishedBy=publishedBy;
			_releasePublishSigner=releasePublishSigner;
			_dateTimeUtc=dateTimeUtc;
		}

		///<summary>Publishes, or goes on with it after a call that threw. Throws ReleaseSigningException when it must not be published unsigned, and ApiException (GetMessage).</summary>
		public ReleaseManifest Publish() {
			ApiSession apiSession=ReleasesThroughApi.GetSession();
			_prepared??=Prepare(apiSession,isRuntimeSent:false);
			try {
				try {
					return Send(apiSession,_prepared);
				}
				catch(ApiException ex) when(ex.Code=="parts_missing" && _prepared.Runtime==null && _prepared.ArrayRuntimeManifest!=null) {
					//The published runtime is the same, but what the service has of it is not whole: it gets it anew, in a publish of its own.
					ApiLog.Write("UPDATE-API: the runtime is sent too: "+ex.ToLogLine());
					_prepared=Prepare(apiSession,isRuntimeSent:true);
					return Send(apiSession,_prepared);
				}
			}
			catch(ApiException ex) when(IsAnswerToTheRelease(ex)) {
				bool isKeyUnknown=ex.Code=="release_not_signed" && _releasePublishSigner!=null && _prepared.SignatureBase64=="";
				_prepared=null;//the next try asks anew which key and which runtime are published
				if(isKeyUnknown) {
					ApiLog.Write("UPDATE-API: published without a signature, as the service named no release key: "+ex.ToLogLine());
					throw new ReleaseSigningException(KEY_NOT_KNOWN_YET);
				}
				throw;
			}
			finally {
				ReleaseFromApi.Forget();//Help > Update shows what is published now
			}
		}

		///<summary>True for a refusal that the same request would get again.</summary>
		private static bool IsAnswerToTheRelease(ApiException ex) {
			return (ex.Status==409 && ex.Code!="publish_running") || (ex.Status==422 && ex.Code!="sha256_mismatch");
		}

		private Prepared Prepare(ApiSession apiSession,bool isRuntimeSent) {
			SystemPublishedRelease? systemPublishedRelease=apiSession.Send<SystemPublishedRelease>(new ApiCall(ApiOperations.GetPublishedRelease)).Value;
			Prepared prepared=new Prepared();
			ReleaseRuntimePart? releaseRuntimePart=ForkReleases.GetRuntimePart(_folder);
			if(releaseRuntimePart!=null) {
				ReleaseRuntimePart? releaseRuntimePartPublished=isRuntimeSent ? null : ReadRuntimePart(systemPublishedRelease);
				if(releaseRuntimePartPublished!=null && releaseRuntimePartPublished.IsSameAs(releaseRuntimePart)) {
					releaseRuntimePart.ArchiveSha256=releaseRuntimePartPublished.ArchiveSha256;
				}
				else {
					prepared.Runtime=new Archive("Runtime",ForkReleases.BuildRuntimeArchive(_folder,releaseRuntimePart));
				}
				prepared.ArrayRuntimeManifest=Encoding.UTF8.GetBytes(releaseRuntimePart.SerializeManifest());
			}
			prepared.Manifest=ForkReleases.BuildRelease(_folder,_releaseIdentity,_publishedBy,_dateTimeUtc??DateTime.UtcNow,out byte[] arrayArchive,releaseRuntimePart);
			prepared.Program=new Archive("Program",arrayArchive);
			prepared.ArrayManifest=Encoding.UTF8.GetBytes(prepared.Manifest.Serialize());
			ReleaseKeyRow? releaseKeyRow=ReleaseKeyRow.TryParse(ReleaseSigning.DecodeRow(systemPublishedRelease?.ReleaseKey));
			if(releaseKeyRow==null && _releasePublishSigner!=null) {
				//The service answers from a copy, and the first question makes it look at the rows: it is asked again after the archives, before anything is sent.
				systemPublishedRelease=apiSession.Send<SystemPublishedRelease>(new ApiCall(ApiOperations.GetPublishedRelease)).Value;
				releaseKeyRow=ReleaseKeyRow.TryParse(ReleaseSigning.DecodeRow(systemPublishedRelease?.ReleaseKey));
			}
			prepared.SignatureBase64=ReleaseKeys.SignForPublish(prepared.ArrayManifest,_releasePublishSigner,releaseKeyRow,out bool isSigned);
			prepared.Manifest.IsSigned=isSigned;
			prepared.Manifest.PublishWarning="";
			return prepared;
		}

		private static ReleaseRuntimePart? ReadRuntimePart(SystemPublishedRelease? systemPublishedRelease) {
			if(string.IsNullOrEmpty(systemPublishedRelease?.RuntimeManifest)) {
				return null;
			}
			try {
				return ReleaseRuntimePart.ParseManifest(Encoding.UTF8.GetString(Convert.FromBase64String(systemPublishedRelease!.RuntimeManifest!)));
			}
			catch(FormatException) {
				return null;//sent anew
			}
		}

		private ReleaseManifest Send(ApiSession apiSession,Prepared prepared) {
			if(prepared.Runtime!=null) {
				SendArchive(apiSession,prepared.PublishKey,prepared.Runtime);
			}
			SendArchive(apiSession,prepared.PublishKey,prepared.Program);
			//As JSON: the service wants the signature and the runtime named also when there is none, and an object's null is left out.
			apiSession.Send<SystemPublishedRelease>(new ApiCall(ApiOperations.FinishReleasePublish) { Timeout=_timeSpanFinish,Body=new JsonObject {
				[nameof(SystemReleasePublish.PublishKey)]=prepared.PublishKey.ToString("D"),
				[nameof(SystemReleasePublish.Manifest)]=Convert.ToBase64String(prepared.ArrayManifest),
				[nameof(SystemReleasePublish.Signature)]=prepared.SignatureBase64=="" ? null : prepared.SignatureBase64,
				[nameof(SystemReleasePublish.RuntimeManifest)]=prepared.ArrayRuntimeManifest==null ? null : Convert.ToBase64String(prepared.ArrayRuntimeManifest) } });
			return prepared.Manifest;
		}

		private void SendArchive(ApiSession apiSession,Guid publishKey,Archive archive) {
			int countSentAgain=0;
			while(archive.Received<archive.Bytes.LongLength) {
				int position=(int)archive.Received;
				int length=Math.Min(PartBytes,archive.Bytes.Length-position);
				string sha256=Convert.ToHexString(SHA256.HashData(archive.Bytes.AsSpan(position,length))).ToLowerInvariant();
				JsonObject body=new JsonObject { ["PublishKey"]=publishKey.ToString("D"),["Archive"]=archive.Name,["ArchiveSize"]=archive.Bytes.LongLength,["Position"]=(long)position,["Sha256"]=sha256 };
				try {
					apiSession.SendMultipart<SystemReleaseReceived>(new ApiCall(ApiOperations.PublishReleasePart) { Body=body,MultipartJsonName="Part",Timeout=_timeSpanPart,
						FilePart=new ApiFilePart("File",MEDIA_FILE,() => new MemoryStream(archive.Bytes,position,length,writable:false),length,PartBytes) },new[] { MEDIA_FILE });
				}
				catch(ApiException ex) when(ex.Code=="sha256_mismatch" && countSentAgain<2) {
					countSentAgain++;//changed on its way
					continue;
				}
				countSentAgain=0;
				archive.Received=position+length;
			}
		}

		///<summary>The service's words say what is in the way: this computer's own publish from before, which gives way seconds after its last part, another computer's, or one that the server finishes.
		///Of the last ones nobody knows how long they take; Retry-After is then SECONDS_UNKNOWN.</summary>
		private static string GetRunningMessage(ApiException ex) {
			string message=(ex.UserDetail=="" ? ex.Message : ex.UserDetail).TrimEnd('.')+".";
			if(ex.RetryAfterSeconds>0 && ex.RetryAfterSeconds<SECONDS_UNKNOWN) {
				return message+" Try again in "+(ex.RetryAfterSeconds==1 ? "a second" : ex.RetryAfterSeconds.Value.ToString(System.Globalization.CultureInfo.CurrentCulture)+" seconds")+".";
			}
			return message+" It can take up to ten minutes. Look in Help > Update which release is published before you try again.";
		}

		///<summary>What the person publishing is told. The other computers keep the release they have, whatever it was.</summary>
		public static string GetMessage(ApiException ex) {
			switch(ex.Code) {
				case "publish_running":
					return GetRunningMessage(ex);
				case "release_not_newer":
					return "The published release is newer than this one, so it was not replaced.";
				case "release_not_signed":
					return "The release is not signed with the practice's release key, so it was not published. Publish it on the computer that holds the key, or replace the key in Update Setup.";
				case "release_wrong_signature":
					return "The signature does not match the release, so it was not published. Try again.";
				case "invalid_release":
				case "parts_missing":
				case "part_differs":
					return "The OpenPMS API could not read the release as it arrived, so it was not published. Try again.";
				case "store_unavailable":
					return "The server has no room for the release, or can't use its folder. Whoever looks after the server can see why in its log.";
				default:
					return "Publishing the release failed: "+ex.Message;
			}
		}
	}
}
