// THE-SWITCH (docs/specs/api-reads.md, section 11): before the first test of every project the areas of the program are what they were before they moved to the OpenPMS API, whatever this release does: the
// program's own way with a database stays tested as long as it is there. A test of the way through the API says so itself (ApiRouting.FuncIsRoutedOverride, FuncIsReadRoutedOverride). What this release does is
// in ApiRouting.AreasOfRelease and AreasReadOfRelease, which nothing here changes. tests\Directory.Build.props links this file into every test project; TestCodePages.Register calls it.
// By name, since some of the projects have nothing of the business library.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Reflection;

namespace OpenPmsDentalTests {
	public static class TestAreas {
		private const string NAME_BUSINESS="OpenPmsDentalBusiness";
		///<summary>Saved through the API in every version with an OpenPMS API that a test still knows.</summary>
		private static readonly string[] _arrayAreas=new[] { "Maintenance","Email","CommOptOut","Recalls","Statements","PatientMerge" };

		public static void SetAsBefore() {
			Type typeRouting=Type.GetType(NAME_BUSINESS+".Api.ApiRouting, "+NAME_BUSINESS,throwOnError:false);
			if(typeRouting==null) {
				return;//a project without the business library
			}
			Type typeArea=typeRouting.Assembly.GetType(NAME_BUSINESS+".Api.ApiArea",throwOnError:true);
			Array arrayAreas=Array.CreateInstance(typeArea,_arrayAreas.Length);
			for(int i=0;i<_arrayAreas.Length;i++) {
				arrayAreas.SetValue(Enum.Parse(typeArea,_arrayAreas[i]),i);
			}
			Set(typeRouting,"AreasInThisBuildOverride",arrayAreas);
			Set(typeRouting,"AreasReadInThisBuildOverride",Array.CreateInstance(typeArea,0));
		}

		private static void Set(Type typeRouting,string name,Array arrayAreas) {
			PropertyInfo propertyInfo=typeRouting.GetProperty(name,BindingFlags.Static|BindingFlags.Public);
			if(propertyInfo==null) {
				throw new InvalidOperationException("ApiRouting has no "+name+" any more: tests/Shared/TestAreas.cs sets it by name.");
			}
			propertyInfo.SetValue(null,arrayAreas);
		}
	}
}
