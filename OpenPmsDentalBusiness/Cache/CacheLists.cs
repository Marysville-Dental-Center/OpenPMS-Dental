// RD-1, L2 (docs/specs/api-reads.md, section 3.3): which lists in memory belong to which InvalidType, so that a refresh through the OpenPMS API asks for all of them in one call. The same as
// Cache.GetCacheDs has, which reads them one by one from the database; a test (CacheListsTests) holds the two together.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using System.Linq;

namespace OpenPmsDentalBusiness {
	///<summary>By InvalidType, the names of the classes whose caches Cache.GetCacheDs refreshes.</summary>
	public static class CacheLists {
		public static readonly IReadOnlyDictionary<InvalidType,string[]> ByType=new Dictionary<InvalidType,string[]> {
			[InvalidType.AccountingAutoPays]=new[] { nameof(AccountingAutoPays) },
			[InvalidType.AlertCategories]=new[] { nameof(AlertCategories) },
			[InvalidType.AlertCategoryLinks]=new[] { nameof(AlertCategoryLinks) },
			[InvalidType.ApiSubscriptions]=new[] { nameof(ApiSubscriptions) },
			[InvalidType.AppointmentTypes]=new[] { nameof(AppointmentTypes) },
			[InvalidType.AutoCodes]=new[] { nameof(AutoCodes),nameof(AutoCodeItems),nameof(AutoCodeConds) },
			[InvalidType.Automation]=new[] { nameof(Automations) },
			[InvalidType.AutoNotes]=new[] { nameof(AutoNotes),nameof(AutoNoteControls) },
			[InvalidType.Carriers]=new[] { nameof(Carriers) },
			[InvalidType.ClaimForms]=new[] { nameof(ClaimFormItems),nameof(ClaimForms) },
			[InvalidType.ClearHouses]=new[] { nameof(Clearinghouses) },
			[InvalidType.ClinicErxs]=new[] { nameof(ClinicErxs) },
			[InvalidType.ClinicPrefs]=new[] { nameof(ClinicPrefs) },
			[InvalidType.CodeGroups]=new[] { nameof(CodeGroups) },
			[InvalidType.Computers]=new[] { nameof(Computers),nameof(Printers) },
			[InvalidType.Defs]=new[] { nameof(Defs) },
			[InvalidType.DentalSchools]=new[] { nameof(SchoolClasses),nameof(SchoolCourses) },
			[InvalidType.DictCustoms]=new[] { nameof(DictCustoms) },
			[InvalidType.Diseases]=new[] { nameof(DiseaseDefs),nameof(ICD9s) },
			[InvalidType.DisplayFields]=new[] { nameof(ChartViews),nameof(DisplayFields) },
			[InvalidType.DisplayReports]=new[] { nameof(DisplayReports) },
			[InvalidType.Ebills]=new[] { nameof(Ebills) },
			[InvalidType.ElectIDs]=new[] { nameof(ElectIDs) },
			[InvalidType.Email]=new[] { nameof(EmailAddresses),nameof(EmailTemplates),nameof(EmailAutographs) },
			[InvalidType.Employees]=new[] { nameof(Employees),nameof(PayPeriods) },
			[InvalidType.Employers]=new[] { nameof(Employers) },
			[InvalidType.FeeScheds]=new[] { nameof(FeeScheds) },
			[InvalidType.HL7Defs]=new[] { nameof(HL7Defs),nameof(HL7DefMessages),nameof(HL7DefSegments),nameof(HL7DefFields) },
			[InvalidType.InsCats]=new[] { nameof(CovCats),nameof(CovSpans) },
			[InvalidType.InsFilingCodes]=new[] { nameof(InsFilingCodes),nameof(InsFilingCodeSubtypes) },
			[InvalidType.Languages]=new[] { nameof(Lans),nameof(LanguagePats) },
			[InvalidType.Letters]=new[] { nameof(Letters) },
			[InvalidType.LetterMerge]=new[] { nameof(LetterMergeFields),nameof(LetterMerges) },
			[InvalidType.Medications]=new[] { nameof(Medications) },
			[InvalidType.Operatories]=new[] { nameof(Operatories) },
			[InvalidType.OrthoChartTabs]=new[] { nameof(OrthoChartTabs),nameof(OrthoChartTabLinks),nameof(OrthoHardwareSpecs),nameof(OrthoRxs) },
			[InvalidType.PatFields]=new[] { nameof(PatFieldDefs),nameof(PatFieldPickItems),nameof(ApptFieldDefs),nameof(FieldDefLinks) },
			[InvalidType.Pharmacies]=new[] { nameof(Pharmacies) },
			[InvalidType.Prefs]=new[] { nameof(Prefs),nameof(ForkSettings) },
			[InvalidType.ProcButtons]=new[] { nameof(ProcButtons),nameof(ProcButtonItems) },
			[InvalidType.ProcMultiVisits]=new[] { nameof(ProcMultiVisits) },
			[InvalidType.ProcCodes]=new[] { nameof(ProcedureCodes),nameof(ProcCodeNotes) },
			[InvalidType.Programs]=new[] { nameof(Programs),nameof(ProgramProperties) },
			[InvalidType.ProviderErxs]=new[] { nameof(ProviderErxs) },
			[InvalidType.ProviderClinicLink]=new[] { nameof(ProviderClinicLinks) },
			[InvalidType.ProviderIdents]=new[] { nameof(ProviderIdents) },
			[InvalidType.Providers]=new[] { nameof(Providers),nameof(Clinics) },
			[InvalidType.QuickPaste]=new[] { nameof(QuickPasteNotes),nameof(QuickPasteCats) },
			[InvalidType.RecallTypes]=new[] { nameof(RecallTypes),nameof(RecallTriggers) },
			[InvalidType.Referral]=new[] { nameof(Referrals) },
			[InvalidType.ReplicationServers]=new[] { nameof(ReplicationServers) },
			[InvalidType.RequiredFields]=new[] { nameof(RequiredFields),nameof(RequiredFieldConditions) },
			[InvalidType.Security]=new[] { nameof(Userods),nameof(UserGroups),nameof(GroupPermissions),nameof(UserGroupAttaches) },
			[InvalidType.Sheets]=new[] { nameof(SheetDefs),nameof(SheetFieldDefs),nameof(EFormDefs),nameof(EFormFieldDefs),nameof(EFormImportRules) },
			[InvalidType.SigMessages]=new[] { nameof(SigElementDefs),nameof(SigButDefs) },
			[InvalidType.Sites]=new[] { nameof(Sites) },
			[InvalidType.Sops]=new[] { nameof(Sops) },
			[InvalidType.StateAbbrs]=new[] { nameof(StateAbbrs) },
			[InvalidType.TimeCardRules]=new[] { nameof(TimeCardRules) },
			[InvalidType.ToolButsAndMounts]=new[] { nameof(ToolButItems),nameof(MountDefs),nameof(ImagingDevices) },
			[InvalidType.UserClinics]=new[] { nameof(UserClinics) },
			[InvalidType.UserOdPrefs]=new[] { nameof(UserOdPrefs) },
			[InvalidType.UserQueries]=new[] { nameof(UserQueries) },
			[InvalidType.Vaccines]=new[] { nameof(VaccineDefs),nameof(DrugManufacturers),nameof(DrugUnits) },
			[InvalidType.Views]=new[] { nameof(ApptViews),nameof(ApptViewItems),nameof(AppointmentRules),nameof(ProcApptColors) },
			[InvalidType.Wiki]=new[] { nameof(WikiListHeaderWidths),nameof(WikiPages) },
			[InvalidType.ZipCodes]=new[] { nameof(ZipCodes) },
		};

		///<summary>Each once, in the order of ByType. AllLocal is every type.</summary>
		public static List<string> GetNames(IEnumerable<InvalidType> invalidTypes) {
			HashSet<InvalidType> hashSetTypes=new HashSet<InvalidType>(invalidTypes);
			return ByType.Where(x => hashSetTypes.Contains(InvalidType.AllLocal) || hashSetTypes.Contains(x.Key)).SelectMany(x => x.Value).Distinct().ToList();
		}
	}
}
