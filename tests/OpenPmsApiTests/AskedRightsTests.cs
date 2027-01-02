// Operations that began to ask for a permission with a later server (AskedRights). No database. Synthetic data only.
// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
#nullable enable
using System.Collections.Generic;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;

namespace OpenPmsApi.Tests {
	[TestClass]
	public class AskedRightsTests {
		private const string PATH="/test/items/Combine";

		private static ApiOperation Make(string permission) {
			return new ApiOperation("combineTestItems","POST",PATH,"1.0",needsToken:true,takesIdempotencyKey:true,requiresIfMatch:false,permission:permission,typeRequest:null,typeResponse:null);
		}

		private static SystemCapabilities MakeCapabilities(params string[] arrayFeatures) {
			SystemCapabilities systemCapabilities=new SystemCapabilities();
			SystemPart systemPart=new SystemPart { Name="test",Enabled=true };
			systemPart.Resources.Add(new SystemPartResourcesItem { Path=PATH,Since="1.0",Operations=new List<string> { "combineTestItems" },Features=new List<string>(arrayFeatures) });
			systemCapabilities.Parts.Add(systemPart);
			return systemCapabilities;
		}

		[TestMethod]
		public void IsClosed_OnlyWhereTheServerAsks_AndTheUserHasNoneThatWouldDo() {
			bool HasCombine(EnumPermType enumPermType) => enumPermType==EnumPermType.InsCarrierCombine;
			bool HasNone(EnumPermType enumPermType) => false;
			SystemCapabilities systemCapabilitiesLater=MakeCapabilities("Other",AskedRights.FEATURE);
			Assert.IsTrue(AskedRights.IsClosed(Make("InsCarrierCombine"),systemCapabilitiesLater,HasNone));
			Assert.IsFalse(AskedRights.IsClosed(Make("InsCarrierCombine"),systemCapabilitiesLater,HasCombine));
			Assert.IsFalse(AskedRights.IsClosed(Make("Setup,InsCarrierCombine"),systemCapabilitiesLater,HasCombine),"any one is enough");
			Assert.IsFalse(AskedRights.IsClosed(Make("InsCarrierCombine"),MakeCapabilities("Other"),HasNone),"server 1.0.0 takes it from everybody");
			Assert.IsFalse(AskedRights.IsClosed(Make("InsCarrierCombine"),null,HasNone),"not known: the server says it");
			Assert.IsFalse(AskedRights.IsClosed(Make(""),systemCapabilitiesLater,HasNone),"the specification names none");
			Assert.AreEqual("Not authorized for\r\n"+GroupPermissions.GetDesc(EnumPermType.InsCarrierCombine),AskedRights.GetText(Make("InsCarrierCombine")));
			Assert.AreEqual("InsCarrierCombine SheetDelete",ApiOperations.CombineEmployers.Permission+" "+ApiOperations.DeleteScreenGroup.Permission,"as the specification names them");
			Assert.AreEqual("/employers/Combine /screengroups/{ScreenGroupNum}",ApiOperations.CombineEmployers.PathTemplate+" "+ApiOperations.DeleteScreenGroup.PathTemplate,"where the capabilities list the feature");
		}
	}
}
