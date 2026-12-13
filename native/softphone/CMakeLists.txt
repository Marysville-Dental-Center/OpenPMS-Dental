# opms_sip.dll, the softphone's native library (docs/specs/crm.md, section 4.1): the program's own shim (opms_sip.c) with PJSIP linked
# in statically. Built by tools/Build-Softphone.ps1, which builds PJSIP from its pinned commit first and passes its install folder as
# CMAKE_PREFIX_PATH. x64 only.
# (A $<0:> after an output folder keeps the Visual Studio generator from adding a folder per configuration.)
# Licensed under the GNU Affero General Public License, version 3 or later. See LICENSE in the repository root.
cmake_minimum_required(VERSION 3.28...4.3)
project(opms_sip LANGUAGES C RC)

if(NOT CMAKE_SIZEOF_VOID_P EQUAL 8)
  message(FATAL_ERROR "opms_sip is built for x64 only")
endif()

find_package(Pj CONFIG REQUIRED)

set(OPMS_SIP_OUTPUT_DIR "${CMAKE_CURRENT_SOURCE_DIR}/bin/x64/$<CONFIG>" CACHE PATH "Where opms_sip.dll goes")
set(OPMS_PJSIP_COMMIT "" CACHE STRING "The PJSIP commit this shim is built against (third-party/native-dependencies.json)")

# The release version, for the version resource's product version (opms_sip.rc; CODESIGN-0, docs/specs/code-signing.md section 3.6): the
# AssemblyInformationalVersion of SharedAssemblyInfo.cs, which every .NET file of the program carries as its product version. Read at
# configure time; a change of that file configures again.
set(OPMS_SHARED_ASSEMBLY_INFO "${CMAKE_CURRENT_SOURCE_DIR}/../../SharedAssemblyInfo.cs")
set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS "${OPMS_SHARED_ASSEMBLY_INFO}")
file(READ "${OPMS_SHARED_ASSEMBLY_INFO}" OPMS_SHARED_ASSEMBLY_INFO_TEXT)
if(NOT OPMS_SHARED_ASSEMBLY_INFO_TEXT MATCHES "AssemblyInformationalVersion\\(\"(([0-9]+)\\.([0-9]+)(\\.([0-9]+))?)\"\\)")
  message(FATAL_ERROR "No release version (AssemblyInformationalVersion(\"major.minor[.patch]\")) in ${OPMS_SHARED_ASSEMBLY_INFO}")
endif()
set(OPMS_PRODUCT_VERSION_TEXT "${CMAKE_MATCH_1}")
set(OPMS_PRODUCT_VERSION_MAJOR "${CMAKE_MATCH_2}")
set(OPMS_PRODUCT_VERSION_MINOR "${CMAKE_MATCH_3}")
set(OPMS_PRODUCT_VERSION_PATCH "${CMAKE_MATCH_5}")
if(OPMS_PRODUCT_VERSION_PATCH STREQUAL "")
  set(OPMS_PRODUCT_VERSION_PATCH 0)
endif()
message(STATUS "opms_sip product version ${OPMS_PRODUCT_VERSION_TEXT}")

add_library(opms_sip SHARED opms_sip.c opms_sip.h opms_sip.rc)
target_link_libraries(opms_sip PRIVATE Pj::pjsua-lib)
target_compile_definitions(opms_sip PRIVATE OPMS_SIP_EXPORTS _CRT_SECURE_NO_WARNINGS "OPMS_PJSIP_COMMIT=\"${OPMS_PJSIP_COMMIT}\""
  "OPMS_PRODUCT_VERSION_TEXT=\"${OPMS_PRODUCT_VERSION_TEXT}\"" "OPMS_PRODUCT_VERSION_MAJOR=${OPMS_PRODUCT_VERSION_MAJOR}"
  "OPMS_PRODUCT_VERSION_MINOR=${OPMS_PRODUCT_VERSION_MINOR}" "OPMS_PRODUCT_VERSION_PATCH=${OPMS_PRODUCT_VERSION_PATCH}")
# Warnings as in the program's native code; C4311/C4312 (pointer truncation) are errors, as in Direct2dWrapper.
target_compile_options(opms_sip PRIVATE /W3 /sdl /guard:cf /we4311 /we4312 /we4013 /we4047 /we4133)
target_link_options(opms_sip PRIVATE /guard:cf /DYNAMICBASE /NXCOMPAT /HIGHENTROPYVA)
set_target_properties(opms_sip PROPERTIES
  RUNTIME_OUTPUT_DIRECTORY "${OPMS_SIP_OUTPUT_DIR}$<0:>"
  LIBRARY_OUTPUT_DIRECTORY "${OPMS_SIP_OUTPUT_DIR}$<0:>"
  ARCHIVE_OUTPUT_DIRECTORY "${CMAKE_CURRENT_BINARY_DIR}/lib"
  PDB_OUTPUT_DIRECTORY "${OPMS_SIP_OUTPUT_DIR}$<0:>")
