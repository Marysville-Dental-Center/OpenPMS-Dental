// The program's release channel (docs/specs/fork-rows.md, package FORK-ROWS, section 4.3): the rows of forkreleasepart, the published release's
// program part and runtime part, each a manifest and the segments of its archive. Replaces the release methods of DocumentMiscs, which kept the
// same rows in Open Dental's documentmisc table (DocumentMiscType 100 to 103); ForkReleases reads and writes the release only through this class.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Reflection;

namespace OpenPmsDentalBusiness {
	///<summary>The published release's rows (forkreleasepart). A part is the program part (ProgramManifest and ProgramSegment rows) or the runtime
	///part (RuntimeManifest and RuntimeSegment rows). Middle Tier aware as DocumentMiscs is: a Middle Tier client sends each call to the server (the
	///program publishes over a direct connection only, ForkReleases.Publish). Every value goes in as a parameter.</summary>
	public class ForkReleaseParts {
		///<summary>The manifest's file name of the program part, as it was in documentmisc.</summary>
		public const string FILE_NAME_PROGRAM_MANIFEST="ForkRelease.manifest";
		///<summary>The manifest's file name of the runtime part, as it was in documentmisc.</summary>
		public const string FILE_NAME_RUNTIME_MANIFEST="ForkRuntime.manifest";
		///<summary>The file name of the program part's signature row (UPDATE-SVC).</summary>
		public const string FILE_NAME_PROGRAM_SIGNATURE=ReleaseSigning.SIGNATURE_FILE_NAME;
		///<summary>The file name of the release key row (UPDATE-SVC).</summary>
		public const string FILE_NAME_RELEASE_KEY=ReleaseSigning.KEY_FILE_NAME;

		///<summary>True for the runtime part (RuntimeManifest and RuntimeSegment rows), false for the program part.</summary>
		public static bool IsRuntime(ForkReleasePartType forkReleasePartType) {
			Meth.NoCheckMiddleTierRole();
			return forkReleasePartType==ForkReleasePartType.RuntimeManifest || forkReleasePartType==ForkReleasePartType.RuntimeSegment;
		}

		///<summary>The manifest row type of the part (isRuntime: the runtime part).</summary>
		public static ForkReleasePartType GetManifestType(bool isRuntime) {
			Meth.NoCheckMiddleTierRole();
			return isRuntime ? ForkReleasePartType.RuntimeManifest : ForkReleasePartType.ProgramManifest;
		}

		///<summary>The segment row type of the part (isRuntime: the runtime part).</summary>
		public static ForkReleasePartType GetSegmentType(bool isRuntime) {
			Meth.NoCheckMiddleTierRole();
			return isRuntime ? ForkReleasePartType.RuntimeSegment : ForkReleasePartType.ProgramSegment;
		}

		///<summary>The documentmisc type the same rows had (and, until FORK-ROWS-2, still get for releases before FORK-ROWS): ProgramManifest 100,
		///ProgramSegment 101, RuntimeManifest 102, RuntimeSegment 103. Step 2026121242 maps them the other way.</summary>
		public static DocumentMiscType GetDocumentMiscType(ForkReleasePartType forkReleasePartType) {
			Meth.NoCheckMiddleTierRole();
			switch(forkReleasePartType) {
				case ForkReleasePartType.ProgramManifest:
					return DocumentMiscType.ForkReleaseManifest;
				case ForkReleasePartType.ProgramSegment:
					return DocumentMiscType.ForkReleaseSegment;
				case ForkReleasePartType.RuntimeManifest:
					return DocumentMiscType.ForkRuntimeManifest;
				case ForkReleasePartType.RuntimeSegment:
					return DocumentMiscType.ForkRuntimeSegment;
				default:
					throw new ArgumentOutOfRangeException(nameof(forkReleasePartType),"Not a release part type: "+(int)forkReleasePartType+".");
			}
		}

		///<summary>The manifest row of the part (isRuntime: the runtime part), or null when none is published.</summary>
		public static ForkReleasePart? GetManifest(bool isRuntime) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<ForkReleasePart?>(MethodBase.GetCurrentMethod(),isRuntime);
			}
			if(Api.ReleaseFromApi.IsOn) {//RD-9
				return Api.ReleaseFromApi.GetRow(GetManifestType(isRuntime));
			}
			string command="SELECT * FROM forkreleasepart WHERE PartType="+POut.Int((int)GetManifestType(isRuntime))+" ORDER BY ForkReleasePartNum DESC LIMIT 1";
			return Crud.ForkReleasePartCrud.SelectOne(command);
		}

		///<summary>Every segment of the part's archive (isRuntime: the runtime part), with its data, ordered by segment number.</summary>
		public static List<ForkReleasePart> GetSegments(bool isRuntime) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<List<ForkReleasePart>>(MethodBase.GetCurrentMethod(),isRuntime);
			}
			if(Api.ReleaseFromApi.IsOn) {//RD-9
				return Api.ReleaseFromApi.GetSegments(GetSegmentType(isRuntime));
			}
			string command="SELECT * FROM forkreleasepart WHERE PartType="+POut.Int((int)GetSegmentType(isRuntime))+" ORDER BY FileName,ForkReleasePartNum";
			return Crud.ForkReleasePartCrud.SelectMany(command);
		}

		///<summary>Replaces the part (isRuntime: the runtime part): deletes its manifest and segments (the program part: and its signature row),
		///inserts the new segments (file names 0001 and up), then the program part's signature when one is given (UPDATE-SVC,
		///docs/specs/update-service.md section 5.2), then the manifest last, so a reader that finds a manifest finds its segments and its signature
		///too (the manifest's archive hash catches a half-written part). The other part's rows and the release key are not touched.</summary>
		public static void Replace(bool isRuntime,string manifestBase64,List<string> listSegmentsBase64,string signatureBase64="") {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),isRuntime,manifestBase64,listSegmentsBase64,signatureBase64);
				return;
			}
			if(isRuntime && !string.IsNullOrEmpty(signatureBase64)) {
				throw new ArgumentException("Only the program part is signed.",nameof(signatureBase64));
			}
			string command="DELETE FROM forkreleasepart WHERE PartType IN ("+POut.Int((int)GetManifestType(isRuntime))+","
				+POut.Int((int)GetSegmentType(isRuntime))
				+(isRuntime ? "" : ","+POut.Int((int)ForkReleasePartType.ProgramManifestSignature))+")";
			Db.NonQ(command);
			for(int i=0;i<listSegmentsBase64.Count;i++) {
				ForkReleasePart forkReleasePartSegment=new ForkReleasePart();
				forkReleasePartSegment.PartType=GetSegmentType(isRuntime);
				forkReleasePartSegment.FileName=(i+1).ToString("0000",System.Globalization.CultureInfo.InvariantCulture);
				forkReleasePartSegment.DateCreated=DateTime.Today;
				forkReleasePartSegment.RawBase64=listSegmentsBase64[i];
				Crud.ForkReleasePartCrud.Insert(forkReleasePartSegment);
			}
			if(!string.IsNullOrEmpty(signatureBase64)) {
				ForkReleasePart forkReleasePartSignature=new ForkReleasePart();
				forkReleasePartSignature.PartType=ForkReleasePartType.ProgramManifestSignature;
				forkReleasePartSignature.FileName=FILE_NAME_PROGRAM_SIGNATURE;
				forkReleasePartSignature.DateCreated=DateTime.Today;
				forkReleasePartSignature.RawBase64=signatureBase64;
				Crud.ForkReleasePartCrud.Insert(forkReleasePartSignature);
			}
			ForkReleasePart forkReleasePartManifest=new ForkReleasePart();
			forkReleasePartManifest.PartType=GetManifestType(isRuntime);
			forkReleasePartManifest.FileName=isRuntime ? FILE_NAME_RUNTIME_MANIFEST : FILE_NAME_PROGRAM_MANIFEST;
			forkReleasePartManifest.DateCreated=DateTime.Today;
			forkReleasePartManifest.RawBase64=manifestBase64;
			Crud.ForkReleasePartCrud.Insert(forkReleasePartManifest);
		}

		///<summary>The one row of a single-row type (ProgramManifestSignature, ReleaseKey; UPDATE-SVC), or null when there is none.</summary>
		public static ForkReleasePart? GetSingle(ForkReleasePartType forkReleasePartType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetObject<ForkReleasePart?>(MethodBase.GetCurrentMethod(),forkReleasePartType);
			}
			if(forkReleasePartType!=ForkReleasePartType.ProgramManifestSignature && forkReleasePartType!=ForkReleasePartType.ReleaseKey) {
				throw new ArgumentOutOfRangeException(nameof(forkReleasePartType),"Not a single-row part type: "+(int)forkReleasePartType+".");
			}
			if(Api.ReleaseFromApi.IsOn) {//RD-9
				return Api.ReleaseFromApi.GetRow(forkReleasePartType);
			}
			string command="SELECT * FROM forkreleasepart WHERE PartType="+POut.Int((int)forkReleasePartType)+" ORDER BY ForkReleasePartNum DESC LIMIT 1";
			return Crud.ForkReleasePartCrud.SelectOne(command);
		}

		///<summary>Replaces the public part of the office's release key (UPDATE-SVC, docs/specs/update-service.md section 4.4): one row of type
		///ReleaseKey, file name ReleaseKey.txt. The published release and its signature are not touched.</summary>
		public static void ReplaceReleaseKey(string releaseKeyBase64) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				Meth.GetVoid(MethodBase.GetCurrentMethod(),releaseKeyBase64);
				return;
			}
			Db.NonQ("DELETE FROM forkreleasepart WHERE PartType="+POut.Int((int)ForkReleasePartType.ReleaseKey));
			ForkReleasePart forkReleasePartKey=new ForkReleasePart();
			forkReleasePartKey.PartType=ForkReleasePartType.ReleaseKey;
			forkReleasePartKey.FileName=FILE_NAME_RELEASE_KEY;
			forkReleasePartKey.DateCreated=DateTime.Today;
			forkReleasePartKey.RawBase64=releaseKeyBase64;
			Crud.ForkReleasePartCrud.Insert(forkReleasePartKey);
		}

		///<summary>Number of rows of the type, without reading their data.</summary>
		public static long CountForType(ForkReleasePartType forkReleasePartType) {
			if(RemotingClient.MiddleTierRole==MiddleTierRole.ClientMT) {
				return Meth.GetLong(MethodBase.GetCurrentMethod(),forkReleasePartType);
			}
			string command="SELECT COUNT(*) FROM forkreleasepart WHERE PartType="+POut.Int((int)forkReleasePartType);
			return PIn.Long(Db.GetScalar(command));
		}
	}

	///<summary>The release table's rows through ForkReleaseParts (Middle Tier aware), the program's row source for ForkReleases' download and check
	///(ForkReleaseCore.cs, UPDATE-SVC). Stateless.</summary>
	public class ForkReleasePartsRowSource:IReleaseRowSource {
		public static readonly ForkReleasePartsRowSource Instance=new ForkReleasePartsRowSource();

		public string? GetManifestBase64(bool isRuntime) {
			ForkReleasePart? forkReleasePart=ForkReleaseParts.GetManifest(isRuntime);
			return forkReleasePart==null ? null : forkReleasePart.RawBase64??"";
		}

		public List<string> GetSegmentsBase64(bool isRuntime) {
			return ForkReleaseParts.GetSegments(isRuntime).ConvertAll(x => x.RawBase64??"");
		}

		///<summary>UPDATE-API: the row of a type that has one row (the signature, the release key), or null.</summary>
		public string? GetSingleBase64(ForkReleasePartType forkReleasePartType) {
			return ForkReleaseParts.GetSingle(forkReleasePartType)?.RawBase64;
		}
	}
}
