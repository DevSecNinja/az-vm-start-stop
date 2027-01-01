# Changelog

## [2.0.1](https://github.com/DevSecNinja/az-vm-start-stop/compare/v2.0.0...v2.0.1) (2027-01-01)


### Bug Fixes

* **release:** attach the function package before publishing the release ([#200](https://github.com/DevSecNinja/az-vm-start-stop/issues/200)) ([32a91bb](https://github.com/DevSecNinja/az-vm-start-stop/commit/32a91bb354e48361546c0cc95eb6997fce0cf2ca))

## [2.0.0](https://github.com/DevSecNinja/az-vm-start-stop/compare/v1.1.0...v2.0.0) (2026-12-31)


### ⚠ BREAKING CHANGES

* **runtime:** target .NET 10 (LTS) ([#196](https://github.com/DevSecNinja/az-vm-start-stop/issues/196))

### Features

* add idle-based auto-stop from VM-reported tags ([#187](https://github.com/DevSecNinja/az-vm-start-stop/issues/187)) ([7c20728](https://github.com/DevSecNinja/az-vm-start-stop/commit/7c20728253ceb8311f98682b64550848262342b3))
* **deps:** update dependency microsoft.azure.functions.worker.sdk ( 2.0.7 ➔ 2.1.0 ) [automerge] ([#46](https://github.com/DevSecNinja/az-vm-start-stop/issues/46)) ([29a0d06](https://github.com/DevSecNinja/az-vm-start-stop/commit/29a0d060c57e4486011339fd105417d91d1d0acf))
* **deps:** update dependency microsoft.net.test.sdk ( 18.7.0 ➔ 18.8.1 ) [automerge] ([#40](https://github.com/DevSecNinja/az-vm-start-stop/issues/40)) ([15c7bc9](https://github.com/DevSecNinja/az-vm-start-stop/commit/15c7bc95c9abef10765e4d4b6db4a6a586f1f56b))
* **github-release:** update release jdx/mise ( v2026.6.14 ➔ v2026.7.0 ) [automerge] ([#41](https://github.com/DevSecNinja/az-vm-start-stop/issues/41)) ([c41b6f7](https://github.com/DevSecNinja/az-vm-start-stop/commit/c41b6f7fbd48c0586037ca0bec27b1517fa6a1c8))
* **github-release:** update release jdx/mise ( v2026.7.18 ➔ v2026.8.0 ) [automerge] ([#56](https://github.com/DevSecNinja/az-vm-start-stop/issues/56)) ([443544d](https://github.com/DevSecNinja/az-vm-start-stop/commit/443544d686e9eded61180f37e5298df42e3ceb3c))
* **github-tag:** update tag devsecninja/ai-toolkit ( v0.7.0 ➔ v0.8.0 ) [automerge] ([#35](https://github.com/DevSecNinja/az-vm-start-stop/issues/35)) ([ea9f181](https://github.com/DevSecNinja/az-vm-start-stop/commit/ea9f181c7f36a9602f22c81c4f0880ff1f9f4009))
* **mise:** update tool zizmor ( 1.26.1 ➔ 1.27.0 ) [automerge] ([#49](https://github.com/DevSecNinja/az-vm-start-stop/issues/49)) ([cbff6db](https://github.com/DevSecNinja/az-vm-start-stop/commit/cbff6dbdf4bda333a5fe7265a3187b918d5acc49))
* **mise:** update tool zizmor ( 1.27.0 ➔ 1.28.0 ) [automerge] ([#52](https://github.com/DevSecNinja/az-vm-start-stop/issues/52)) ([a557638](https://github.com/DevSecNinja/az-vm-start-stop/commit/a557638895141146f0a6abffeb78059353f1cd4b))
* **mise:** update tool zizmor ( 1.28.0 ➔ 1.29.0 ) [automerge] ([#57](https://github.com/DevSecNinja/az-vm-start-stop/issues/57)) ([e894c15](https://github.com/DevSecNinja/az-vm-start-stop/commit/e894c15ac4b5695ab8a253d05996d3ce7afa5c0d))


### Bug Fixes

* **agents:** pin security analyzer to Sonnet 5 ([#90](https://github.com/DevSecNinja/az-vm-start-stop/issues/90)) ([fd5e285](https://github.com/DevSecNinja/az-vm-start-stop/commit/fd5e285a51a3ee3586b868247ea569ab8d768621))
* **apm:** regenerate apm.lock.yaml with APM 1.0 so Renovate can update it ([#192](https://github.com/DevSecNinja/az-vm-start-stop/issues/192)) ([14a4e16](https://github.com/DevSecNinja/az-vm-start-stop/commit/14a4e1692550bc0baaa0e1f14740641746fffcb1))
* **ci:** drop the workflow-level write grant from config-sync ([#176](https://github.com/DevSecNinja/az-vm-start-stop/issues/176)) ([76ba3be](https://github.com/DevSecNinja/az-vm-start-stop/commit/76ba3be63d0828a69ee555b325b22e43d2247ac1))
* **ci:** grant issues write permission to config sync ([#145](https://github.com/DevSecNinja/az-vm-start-stop/issues/145)) ([7bca018](https://github.com/DevSecNinja/az-vm-start-stop/commit/7bca0187635182cc90aaaf9c33be236b3bcb89d8))
* **deps:** update dotnet monorepo [automerge] ([#39](https://github.com/DevSecNinja/az-vm-start-stop/issues/39)) ([8c211b7](https://github.com/DevSecNinja/az-vm-start-stop/commit/8c211b7bb45489e9e78a539931e8477a4ae97a32))
* **github-release:** update release jdx/mise ( v2026.6.11 ➔ v2026.6.14 ) [automerge] ([#37](https://github.com/DevSecNinja/az-vm-start-stop/issues/37)) ([59772ec](https://github.com/DevSecNinja/az-vm-start-stop/commit/59772ec0b167a90c89d1e8f9b24760b0deeea290))
* **github-release:** update release jdx/mise ( v2026.7.0 ➔ v2026.7.5 ) [automerge] ([#43](https://github.com/DevSecNinja/az-vm-start-stop/issues/43)) ([94e267e](https://github.com/DevSecNinja/az-vm-start-stop/commit/94e267e1254d8f712a603fae5336074d4fafc7c8))
* **github-release:** update release jdx/mise ( v2026.7.12 ➔ v2026.7.13 ) [automerge] ([#53](https://github.com/DevSecNinja/az-vm-start-stop/issues/53)) ([06b51f0](https://github.com/DevSecNinja/az-vm-start-stop/commit/06b51f08cd2ceb79bcbd229f3d73d8bd5d0595e0))
* **github-release:** update release jdx/mise ( v2026.7.13 ➔ v2026.7.14 ) [automerge] ([#54](https://github.com/DevSecNinja/az-vm-start-stop/issues/54)) ([61277ac](https://github.com/DevSecNinja/az-vm-start-stop/commit/61277aced343449e2eb404c8ac0e7079157ea334))
* **github-release:** update release jdx/mise ( v2026.7.14 ➔ v2026.7.18 ) [automerge] ([#55](https://github.com/DevSecNinja/az-vm-start-stop/issues/55)) ([59bb17a](https://github.com/DevSecNinja/az-vm-start-stop/commit/59bb17a9edfaeb11525cca2ead759ca396189d36))
* **github-release:** update release jdx/mise ( v2026.7.5 ➔ v2026.7.7 ) [automerge] ([#47](https://github.com/DevSecNinja/az-vm-start-stop/issues/47)) ([d626e1a](https://github.com/DevSecNinja/az-vm-start-stop/commit/d626e1ac311e1dfaf3ed86f7ad650741d617d073))
* **github-release:** update release jdx/mise ( v2026.7.7 ➔ v2026.7.12 ) [automerge] ([#51](https://github.com/DevSecNinja/az-vm-start-stop/issues/51)) ([091652c](https://github.com/DevSecNinja/az-vm-start-stop/commit/091652cd4fc93d58f804032b814f52aa77990192))
* **mise:** update tool dprint ( 0.55.1 ➔ 0.55.2 ) [automerge] ([#48](https://github.com/DevSecNinja/az-vm-start-stop/issues/48)) ([2c56bc4](https://github.com/DevSecNinja/az-vm-start-stop/commit/2c56bc44d331022c4f618cc4d998c404c652ceb8))
* **mise:** update tool lefthook ( 2.1.9 ➔ 2.1.10 ) [automerge] ([#44](https://github.com/DevSecNinja/az-vm-start-stop/issues/44)) ([1d6f554](https://github.com/DevSecNinja/az-vm-start-stop/commit/1d6f554c8ea0ea9c664ded861fe2fc35d585fdad))
* **mise:** update tool pipx:checkov ( 3.3.6 ➔ 3.3.8 ) [automerge] ([#45](https://github.com/DevSecNinja/az-vm-start-stop/issues/45)) ([4e5a349](https://github.com/DevSecNinja/az-vm-start-stop/commit/4e5a34914ab40b39056566978bde2cdc26b7846f))
* **mise:** update tool pipx:checkov ( 3.3.8 ➔ 3.3.9 ) [automerge] ([#58](https://github.com/DevSecNinja/az-vm-start-stop/issues/58)) ([01b8c75](https://github.com/DevSecNinja/az-vm-start-stop/commit/01b8c759ff3e1e3242ecc134da0159f8f29de1f8))
* **runtime:** target .NET 10 (LTS) ([#196](https://github.com/DevSecNinja/az-vm-start-stop/issues/196)) ([91dfc35](https://github.com/DevSecNinja/az-vm-start-stop/commit/91dfc35ca60e584180565f2922efe8339fa75651))
* stop a just-started VM from being idle-stopped on a stale report ([#190](https://github.com/DevSecNinja/az-vm-start-stop/issues/190)) ([a3ab1de](https://github.com/DevSecNinja/az-vm-start-stop/commit/a3ab1debcc6f5e359c9d93338bea3d49813b2e43))

## [1.1.0](https://github.com/DevSecNinja/az-vm-start-stop/compare/v1.0.1...v1.1.0) (2026-07-04)


### Features

* onboard my apm ([d43eadd](https://github.com/DevSecNinja/az-vm-start-stop/commit/d43eaddfb5a64e9e38ffbb9a0bf7568e01ad2b9b))

## [1.0.1](https://github.com/DevSecNinja/az-vm-start-stop/compare/v1.0.0...v1.0.1) (2026-07-03)


### Miscellaneous Chores

* release 1.0.1 ([fc4313d](https://github.com/DevSecNinja/az-vm-start-stop/commit/fc4313d7eb418bdcea272a73fd178ac3d1650751))

## [1.0.0](https://github.com/DevSecNinja/az-vm-start-stop/compare/v0.1.0...v1.0.0) (2026-07-03)


### ⚠ BREAKING CHANGES

* pin Azure Functions Worker to v1 (v2 broke runtime on Flex)

### Features

* add near-real-time liveness alert for the function ([d60d9c9](https://github.com/DevSecNinja/az-vm-start-stop/commit/d60d9c9bda3e35efb75facd9866594fac9516015))
* add tag-driven auto-stop (AutoStop) and rename to az-vm-start-stop ([3b123a1](https://github.com/DevSecNinja/az-vm-start-stop/commit/3b123a1daf9db4429875582690d125bbb3b73af8))
* add tag-driven auto-stop and rename to az-vm-start-stop ([4467edd](https://github.com/DevSecNinja/az-vm-start-stop/commit/4467edda0a28ea47133d14e6842a1ad1746cc532))
* confirm start/stop completion with timeout, add tests and docs ([0acff39](https://github.com/DevSecNinja/az-vm-start-stop/commit/0acff39c38922d13b2331ff7a179e69040205831))
* **deps:** update azure azure-sdk-for-net monorepo [automerge] ([#8](https://github.com/DevSecNinja/az-vm-start-stop/issues/8)) ([39575b6](https://github.com/DevSecNinja/az-vm-start-stop/commit/39575b65771c4b302213f78268e7b85c961af6b8))
* **deps:** Update azure-functions-dotnet-worker monorepo ([#14](https://github.com/DevSecNinja/az-vm-start-stop/issues/14)) ([3c02ff8](https://github.com/DevSecNinja/az-vm-start-stop/commit/3c02ff8557e4bfcb0e6fa0a991c75ebbb94b3cc9))
* **deps:** update azure-functions-dotnet-worker monorepo [automerge] ([#9](https://github.com/DevSecNinja/az-vm-start-stop/issues/9)) ([a33230d](https://github.com/DevSecNinja/az-vm-start-stop/commit/a33230d2c9c8d6c48c70b5d0b9230d614199e6fd))
* **deps:** update dependency microsoft.net.test.sdk ( 17.11.1 ➔ 17.14.1 ) [automerge] ([#10](https://github.com/DevSecNinja/az-vm-start-stop/issues/10)) ([c352a0e](https://github.com/DevSecNinja/az-vm-start-stop/commit/c352a0e12d9b53305cff8bd2c16a2ce42a5000d5))
* **deps:** Update dependency Microsoft.NET.Test.Sdk ( 17.14.1 ➔ 18.6.0 ) ([#16](https://github.com/DevSecNinja/az-vm-start-stop/issues/16)) ([14c8565](https://github.com/DevSecNinja/az-vm-start-stop/commit/14c8565ba956fad48319d2f15fff2c5035585874))
* **deps:** update dependency microsoft.net.test.sdk ( 18.6.0 ➔ 18.7.0 ) [automerge] ([#21](https://github.com/DevSecNinja/az-vm-start-stop/issues/21)) ([ec006a2](https://github.com/DevSecNinja/az-vm-start-stop/commit/ec006a23986410494f1aae56cd396b903635caf1))
* **deps:** update dependency ncrontab.signed ( 3.3.3 ➔ 3.4.0 ) [automerge] ([#11](https://github.com/DevSecNinja/az-vm-start-stop/issues/11)) ([371aea2](https://github.com/DevSecNinja/az-vm-start-stop/commit/371aea2a966007e6cad65cbf3556ecdbac8fe348))
* **deps:** Update dependency xunit.runner.visualstudio ( 2.8.2 ➔ 3.1.5 ) ([#17](https://github.com/DevSecNinja/az-vm-start-stop/issues/17)) ([0682235](https://github.com/DevSecNinja/az-vm-start-stop/commit/068223514b118d0a148c206e5d05c2ed322e7deb))
* **deps:** Update dotnet monorepo ( 8.0.3 ➔ 10.0.9 ) ([#18](https://github.com/DevSecNinja/az-vm-start-stop/issues/18)) ([e20eef2](https://github.com/DevSecNinja/az-vm-start-stop/commit/e20eef21207ccde2c9a7924a71a2658f0cb109b4))
* **deps:** update Microsoft.ApplicationInsights.WorkerService to 3.1.2 ([#15](https://github.com/DevSecNinja/az-vm-start-stop/issues/15)) ([9df7051](https://github.com/DevSecNinja/az-vm-start-stop/commit/9df7051537246319725585cd0f6745eb30603e1a))
* log every scan step, assumption and error for schedule diagnosis ([92b7d16](https://github.com/DevSecNinja/az-vm-start-stop/commit/92b7d16e60334d7202c155aa0d7cde9031e60782)), closes [#5](https://github.com/DevSecNinja/az-vm-start-stop/issues/5)
* stamp commit SHA into function logs for version traceability ([28b35b5](https://github.com/DevSecNinja/az-vm-start-stop/commit/28b35b5c549ad1089f16d95aa34d3fd943b80454))
* tag-driven Azure VM auto-start Function (.NET 8 isolated) ([975c85c](https://github.com/DevSecNinja/az-vm-start-stop/commit/975c85c353408b64e24f2666d7536d4ac7ee3038))


### Bug Fixes

* **ci:** checkout repo in nightly check so it can run the extracted script ([ea91e24](https://github.com/DevSecNinja/az-vm-start-stop/commit/ea91e24f7b63c73545a6701d649ba7390b0cc82d))
* **deps:** update dependency microsoft.extensions.logging.abstractions ( 8.0.2 ➔ 8.0.3 ) [automerge] ([ed34900](https://github.com/DevSecNinja/az-vm-start-stop/commit/ed3490047e9e23c2d1f4af05bdff5f7698fb361b))
* **deps:** update dependency microsoft.extensions.logging.abstractions ( 8.0.2 ➔ 8.0.3 ) [automerge] ([eac8c17](https://github.com/DevSecNinja/az-vm-start-stop/commit/eac8c17cdb0d4d2b090fd64e933d0a46258497f9))
* **deps:** update dependency xunit ( 2.9.2 ➔ 2.9.3 ) [automerge] ([6fed06a](https://github.com/DevSecNinja/az-vm-start-stop/commit/6fed06a4c40dde81da8193db6cccdf710b5d5189))
* **deps:** update dependency xunit ( 2.9.2 ➔ 2.9.3 ) [automerge] ([1f0c242](https://github.com/DevSecNinja/az-vm-start-stop/commit/1f0c24295dbec90496d349778e6490c53d000095))
* **devcontainer:** install Functions Core Tools from Microsoft's official feed ([9c470ca](https://github.com/DevSecNinja/az-vm-start-stop/commit/9c470cae9bc52220922caa05ba5b7706ac07914a))
* **devcontainer:** use a valid Azure Functions Core Tools feature ([5709502](https://github.com/DevSecNinja/az-vm-start-stop/commit/570950295483477a8f63f3b1cafb2b521f6058fc))
* **infra:** CAF-compliant resource names via azd abbreviations.json ([2fae758](https://github.com/DevSecNinja/az-vm-start-stop/commit/2fae7583918d2850b03f74f97d39ac12b5b4543c))
* **infra:** use __ in app-setting names (Azure rejects ':') ([e22bf78](https://github.com/DevSecNinja/az-vm-start-stop/commit/e22bf78cd1df9bbbd30cb952fd7f279af8bc94b3))
* pin App Insights WorkerService to 2.x; restore Worker v2 ([9990f35](https://github.com/DevSecNinja/az-vm-start-stop/commit/9990f35b239d96ec650aee2070672a3f341932cd))
* register App Insights log-filter removal after AI setup so it wins ([cfaef5b](https://github.com/DevSecNinja/az-vm-start-stop/commit/cfaef5b662499445216c7335f7be0105003f69ff)), closes [#5](https://github.com/DevSecNinja/az-vm-start-stop/issues/5)
* scan all accessible subscriptions, not just the default one ([1998050](https://github.com/DevSecNinja/az-vm-start-stop/commit/19980503061146555ac684d360dda269ff43d3c1)), closes [#5](https://github.com/DevSecNinja/az-vm-start-stop/issues/5)
* surface Information logs and add structured diagnostics for schedule pass ([783f446](https://github.com/DevSecNinja/az-vm-start-stop/commit/783f4464b0c9059b93a69b20c8bc49af5010043b)), closes [#5](https://github.com/DevSecNinja/az-vm-start-stop/issues/5)


### Reverts

* back to Worker v1 to restore service after v2 crash repro ([e1c9b0c](https://github.com/DevSecNinja/az-vm-start-stop/commit/e1c9b0ca4c1753b6bf97e1bc57a15d322734c1b5))
* pin Azure Functions Worker to v1 (v2 broke runtime on Flex) ([9740181](https://github.com/DevSecNinja/az-vm-start-stop/commit/9740181e79dbb00a5ee85564c4cdc0badda3ac43))
