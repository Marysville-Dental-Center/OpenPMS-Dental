// MA-ROUTE-CHART (docs/specs/api-chart-clinical.md, 3.9 and section 9, 63 to 67): the two imports of the Code System Importer through the OpenPMS API: a year's CPT codes, and
// the value sets of a release. This computer reads the files; the API writes all of it or nothing, sets the version or the release, and tells the other computers.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace OpenPmsDentalBusiness.Api.Clinical {
	public static class CodeImports {
		///<summary>Tens of thousands of codes in one request.</summary>
		private static readonly TimeSpan _timeout=TimeSpan.FromMinutes(10);
		///<summary>Someone else imported at the same time: the same call again finishes it.</summary>
		public const string CodeChangedElsewhere="changed_elsewhere";
		///<summary>The codes are the new ones, but the release could not be recorded: the same call again finishes it.</summary>
		public const string CodeReleaseNotRecorded="release_not_recorded";

		///<summary>Every line of the file; regex gives a code and its text. A line that is no code goes along empty: the API skips and counts it.</summary>
		public static ImportCptsResponse ImportCpts(string[] arrayLines,Regex regex,string version) {
			return ClinicalCalls.Save<ImportCptsResponse>(new object(),ApiOperations.ImportCpts,new ImportCptsRequest { Version=version,
				Rows=arrayLines.Select(x => regex.Match(x)).Select(x => new ImportCptsRequestRowsItem { CptCode=x.Groups[1].Value,Description=x.Groups[2].Value }).ToList() },
				timeout:_timeout).Value!;
		}

		///<summary>Every code to keep, the direct reference codes too: one that is not sent is deleted. release: what is recorded of it; the time and the counts of codes are the API's.
		///Sent once more when the API says that this finishes it.</summary>
		public static void ImportValueSets(List<EhrCode> listEhrCodes,EhrValueSetRelease release) {
			ImportEhrValueSetsRequest importEhrValueSetsRequest=new ImportEhrValueSetsRequest { Release=ToRelease(release),
				Rows=listEhrCodes.Select(x => new ImportEhrValueSetsRequestRowsItem { ValueSetOID=x.ValueSetOID??"",ValueSetName=x.ValueSetName??"",QDMCategory=x.QDMCategory??"",
					MeasureIds=x.MeasureIds??"",CodeValue=x.CodeValue??"",Description=x.Description??"",CodeSystem=x.CodeSystem??"",CodeSystemOID=x.CodeSystemOID??"" }).ToList() };
			try {
				Send(importEhrValueSetsRequest);
			}
			catch(ApiException ex) when(ex.Code==CodeChangedElsewhere || ex.Code==CodeReleaseNotRecorded) {
				Send(importEhrValueSetsRequest);
			}
		}

		private static void Send(ImportEhrValueSetsRequest importEhrValueSetsRequest) {
			ClinicalCalls.Save<ImportEhrValueSetsResponse>(new object(),ApiOperations.ImportEhrValueSets,importEhrValueSetsRequest,timeout:_timeout);
		}

		private static EhrValueSetImportRelease ToRelease(EhrValueSetRelease release) {
			return new EhrValueSetImportRelease { Label=release.Label,ManifestFound=release.CountManifestFound,Manifest=release.CountManifest,MeasureCheck=release.MeasureCheck,
				MeasureCheckDirectCodes=release.MeasureCheckDirectCodes,
				Files=release.ListFiles.Select(x => new EhrValueSetImportReleaseFilesItem { Kind=x.Kind.ToString(),FileName=x.FileName,Sha256=x.Sha256,Bytes=x.CountBytes }).ToList(),
				CodeSystemVersions=ToVersions(release.ListCodeSystemVersions,isCounted:false),CodeSystemVersionsUsed=ToVersions(release.ListCodeSystemVersionsUsed,isCounted:true),
				Roles=release.ListRoles.Select(x => new EhrValueSetImportReleaseRolesItem { Role=x.Role,CmsId=x.CmsId,Matched=x.CountMatched,Expected=x.CountExpected,
					IsResolved=x.IsResolved }).ToList() };
		}

		private static List<EhrValueSetCodeSystemVersion> ToVersions(List<EhrCodeSystemVersion> listVersions,bool isCounted) {
			return listVersions.Select(x => new EhrValueSetCodeSystemVersion { CodeSystem=x.CodeSystem,CodeSystemOID=x.CodeSystemOID,Version=x.Version,
				Codes=isCounted ? x.CountCodes : (int?)null }).ToList();
		}
	}
}
