// Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using OpenPmsDentalBusiness;
using OpenPmsDentalBusiness.Api;
using SyntheticData.Infrastructure;
using Db=SyntheticData.Infrastructure.Db;

namespace AdoptionValidation.Tests {
	///<summary>The tool has no OpenPMS API. The program's code that it runs asks a release that reads and saves through one for its address, unless the tool has switched that off. Needs a local server only, no schema of Open
	///Dental: the database is the one that the program begins with (db/init/new-database.sql).</summary>
	[TestClass]
	public class BusinessLayerTests {
		[TestMethod]
		public void Connect_OpensAndRefreshesADatabase_WithoutAnApi_WhateverTheReleaseSwitchesOn() {
			ServerSettings server=new ServerSettings();
			if(!Db.CanConnect(server,out string error)) {
				Assert.Inconclusive("No local MariaDB/MySQL server: "+error);
			}
			string database=Rehearsal.DbPrefix+"t"+DateTime.UtcNow.ToString("yyMMddHHmmss",System.Globalization.CultureInfo.InvariantCulture)+"_"+Process.GetCurrentProcess().Id%100000+"_noapi";
			//As the tool's own process has them: neither what tests/Shared/TestAreas.cs sets for the tests, nor what another test of this process left.
			IReadOnlyList<ApiArea> listAreas=ApiRouting.AreasInThisBuildOverride;
			IReadOnlyList<ApiArea> listAreasRead=ApiRouting.AreasReadInThisBuildOverride;
			ApiRouting.AreasInThisBuildOverride=null;
			ApiRouting.AreasReadInThisBuildOverride=null;
			ApiRouting.FuncIsRoutedOverride=null;
			ApiRouting.FuncIsReadRoutedOverride=null;
			using(Db db=Db.Open(server)) {
				db.Execute("CREATE DATABASE `"+database+"` CHARACTER SET utf8 COLLATE utf8_general_ci");
				try {
					BusinessLayer.Connect(server,database);
					DataCore.NonQ(File.ReadAllText(FindInRepository(Path.Combine("db","init","new-database.sql")),new UTF8Encoding(false)));
					Cache.Refresh(InvalidType.AllLocal);
					Assert.IsTrue(Defs.GetDefsForCategory(DefCat.BillingTypes).Count>0,"The lists come from the database.");
					Assert.IsTrue(ApiRouting.AreasReadInThisBuild.Contains(ApiArea.ReferenceData),"The release reads the lists through the API; without that the test shows nothing.");
					Assert.IsFalse(ApiRouting.IsReadOn());
					Assert.IsFalse(Enum.GetValues(typeof(ApiArea)).Cast<ApiArea>().Any(x => ApiRouting.IsReadRouted(x) || ApiRouting.IsRouted(x)),"Every area.");
				}
				finally {
					ApiRouting.AreasInThisBuildOverride=listAreas;
					ApiRouting.AreasReadInThisBuildOverride=listAreasRead;
					db.Execute("DROP DATABASE IF EXISTS `"+database+"`");
				}
			}
		}

		private static string FindInRepository(string pathRelative) {
			for(DirectoryInfo directoryInfo=new DirectoryInfo(AppContext.BaseDirectory);directoryInfo!=null;directoryInfo=directoryInfo.Parent) {
				string path=Path.Combine(directoryInfo.FullName,pathRelative);
				if(File.Exists(path)) {
					return path;
				}
			}
			throw new FileNotFoundException("Not found above the test's folder.",pathRelative);
		}
	}
}
