# Changelog

## [8.19.1](https://github.com/supabase/supabase-csharp/compare/v8.19.0...v8.19.1) (2027-01-02)


### Bug Fixes

* **auth:** allow changing listeners during a state change ([#1227](https://github.com/supabase/supabase-csharp/issues/1227)) ([19aa64d](https://github.com/supabase/supabase-csharp/commit/19aa64d466c5a484958830cca5ecb689e488eea2))
* **auth:** reject a token when the Auth server redirects the check ([#1233](https://github.com/supabase/supabase-csharp/issues/1233)) ([50ba39e](https://github.com/supabase/supabase-csharp/commit/50ba39e4748db026635b6f2f68e83aefd205f19b))
* don't send the apikey to another host on a redirect ([#1230](https://github.com/supabase/supabase-csharp/issues/1230)) ([27ef43c](https://github.com/supabase/supabase-csharp/commit/27ef43cc344826e111d6bdad91875b77c2347b10))
* **postgrest:** keep filters on columns named like a request option ([#1234](https://github.com/supabase/supabase-csharp/issues/1234)) ([85f565d](https://github.com/supabase/supabase-csharp/commit/85f565d6ab154be5f7902e33f94da0060b83bf42))
* **postgrest:** quote list filter values that the literal would misread ([#1241](https://github.com/supabase/supabase-csharp/issues/1241)) ([0cd19b1](https://github.com/supabase/supabase-csharp/commit/0cd19b1ff0f32e5e2bf57e5948056540ee612a43))
* **postgrest:** send enum filter values as the column stores them ([#1240](https://github.com/supabase/supabase-csharp/issues/1240)) ([0862176](https://github.com/supabase/supabase-csharp/commit/086217647712f3416cd7332fe80b3189034e0d01))
* **realtime:** don't repeat the API key in the handshake headers ([#1231](https://github.com/supabase/supabase-csharp/issues/1231)) ([2e501ae](https://github.com/supabase/supabase-csharp/commit/2e501aea6eebb338fd3b8d6575655241004a4ed2))
* send Storage requests through the shared proxy ([#1225](https://github.com/supabase/supabase-csharp/issues/1225)) ([fc97b6c](https://github.com/supabase/supabase-csharp/commit/fc97b6c9775d250371061f0426ae800392050aff))

## [8.19.0](https://github.com/supabase/supabase-csharp/compare/v8.18.0...v8.19.0) (2026-12-21)


### Features

* **auth:** add Supabase.AspNetCore.Authentication to secure ASP.NET Core APIs ([#1165](https://github.com/supabase/supabase-csharp/issues/1165)) ([765bdc9](https://github.com/supabase/supabase-csharp/commit/765bdc9f7514123dab16d2395c734d3f2c8467f8))
* **auth:** call Supabase as the request's user with AddSupabaseUserClient ([#1189](https://github.com/supabase/supabase-csharp/issues/1189)) ([caf4621](https://github.com/supabase/supabase-csharp/commit/caf46216801f7aa7e09df10d1993dcdf1cf867b9))
* **auth:** verify ES384 and ES512 tokens locally in GetClaimsAsync ([#1190](https://github.com/supabase/supabase-csharp/issues/1190)) ([d2fcf19](https://github.com/supabase/supabase-csharp/commit/d2fcf19099d1f6abb55792e8cc1bb74f2506acc5))
* **postgrest:** generate the database types with supabase gen types --lang csharp ([#1172](https://github.com/supabase/supabase-csharp/issues/1172)) ([646ea1e](https://github.com/supabase/supabase-csharp/commit/646ea1e1a3517e5eaadb2f7804815d02999baf76))


### Bug Fixes

* **auth:** create JwtBearerEvents before the caller's delegate runs ([#1199](https://github.com/supabase/supabase-csharp/issues/1199)) ([e4232f1](https://github.com/supabase/supabase-csharp/commit/e4232f1dce9b71c76ccba2541ef4b479b6a74907))
* **auth:** let a local sign-out succeed when the session is already gone ([#1201](https://github.com/supabase/supabase-csharp/issues/1201)) ([a6c1166](https://github.com/supabase/supabase-csharp/commit/a6c1166b12b9260f16eb78bce2fe4386820b4b05))
* **auth:** return IPostgrestTable from IUserSupabaseClient.From ([#1198](https://github.com/supabase/supabase-csharp/issues/1198)) ([599a277](https://github.com/supabase/supabase-csharp/commit/599a277f1743b715184198eca5bf549cdad6698a))
* **auth:** run OnTokenValidated for tokens the Auth server verifies ([#1197](https://github.com/supabase/supabase-csharp/issues/1197)) ([865c603](https://github.com/supabase/supabase-csharp/commit/865c603236acbbe2a5bc2b9d82296ad7e47255fc))
* **functions:** honor an HttpTimeout above 100 seconds ([#1202](https://github.com/supabase/supabase-csharp/issues/1202)) ([3c2b9cd](https://github.com/supabase/supabase-csharp/commit/3c2b9cd3d7ebae7eec6644693655910ed1505ec3))
* **functions:** prevent duplicate headers with different casing ([#1204](https://github.com/supabase/supabase-csharp/issues/1204)) ([14b1c32](https://github.com/supabase/supabase-csharp/commit/14b1c32c4517a0199850c41dd53c999dcabe43a3))
* **postgrest:** name --csharp-namespace when supabase-typegen finds no namespace ([#1195](https://github.com/supabase/supabase-csharp/issues/1195)) ([890cb85](https://github.com/supabase/supabase-csharp/commit/890cb85d762e49efc696ebb21f570ab2df5d52b0))
* **postgrest:** say which namespace supabase-typegen rejects instead of printing the usage ([#1200](https://github.com/supabase/supabase-csharp/issues/1200)) ([ce1f17a](https://github.com/supabase/supabase-csharp/commit/ce1f17af995676eb35b845f7502edf1003bef542))
* **postgrest:** show supabase gen types --lang csharp in the supabase-typegen usage ([#1196](https://github.com/supabase/supabase-csharp/issues/1196)) ([12c7576](https://github.com/supabase/supabase-csharp/commit/12c75764171555416c27c27b099ac4b9433c1a43))
* **realtime:** drop a queued message once its timeout is reported ([#1186](https://github.com/supabase/supabase-csharp/issues/1186)) ([22337c7](https://github.com/supabase/supabase-csharp/commit/22337c79cb6a0910bef0fe291950534617fdf772))
* **realtime:** notice when the server ends a channel ([#1187](https://github.com/supabase/supabase-csharp/issues/1187)) ([400817b](https://github.com/supabase/supabase-csharp/commit/400817bbed35141447574cfe5d9ebfaed8daf8d5))
* **realtime:** rejoin a channel after it crashes ([#1191](https://github.com/supabase/supabase-csharp/issues/1191)) ([e958145](https://github.com/supabase/supabase-csharp/commit/e958145143ce26935f48e78eac6f41267100cd3b))
* **realtime:** skip timed-out joins on reconnect ([#1192](https://github.com/supabase/supabase-csharp/issues/1192)) ([4ee4aef](https://github.com/supabase/supabase-csharp/commit/4ee4aeff4a8ae2311dc09e3e54374afc1b133951))
* **storage:** infer the content type on file updates ([#1203](https://github.com/supabase/supabase-csharp/issues/1203)) ([ec06f62](https://github.com/supabase/supabase-csharp/commit/ec06f62d6cdc541c0db557955434becf535b6d50))
* **storage:** keep the original file name on download ([#1185](https://github.com/supabase/supabase-csharp/issues/1185)) ([bc46654](https://github.com/supabase/supabase-csharp/commit/bc46654c55cbe199fbc855da9a49c4ee201cacc6))
* **supabase:** correct the Functions URL for self-hosted projects ([#1205](https://github.com/supabase/supabase-csharp/issues/1205)) ([6f56844](https://github.com/supabase/supabase-csharp/commit/6f56844b61de2f0b646fdde232ffa8d301a632a9))

## [8.18.0](https://github.com/supabase/supabase-csharp/compare/v8.17.0...v8.18.0) (2026-12-16)


### Features

* **auth:** challenge and verify WebAuthn MFA factors ([#1168](https://github.com/supabase/supabase-csharp/issues/1168)) ([f5a5ee8](https://github.com/supabase/supabase-csharp/commit/f5a5ee86d0c470dc2f4b577a018fefa47035b1f0))
* **dependency-injection:** add override to AddSupabase with IServiceProvider ([#1179](https://github.com/supabase/supabase-csharp/issues/1179)) ([8719ee5](https://github.com/supabase/supabase-csharp/commit/8719ee56e3aa1f6ac0da4259e2f5b4e7c0fffccb))
* **postgrest:** filter containment and overlap with a literal of the column's type ([#1144](https://github.com/supabase/supabase-csharp/issues/1144)) ([96021d8](https://github.com/supabase/supabase-csharp/commit/96021d8468a6a031d78feddcf25ccbcb7feb957f))
* **postgrest:** query a table by name with From&lt;T&gt;(tableName) ([#1147](https://github.com/supabase/supabase-csharp/issues/1147)) ([3ca1c46](https://github.com/supabase/supabase-csharp/commit/3ca1c46697b5839f09d573695a1a80328721ab41))
* **postgrest:** record the client span and request duration of every call per the client_spans spec ([#1127](https://github.com/supabase/supabase-csharp/issues/1127)) ([dfd1943](https://github.com/supabase/supabase-csharp/commit/dfd1943eeaed642cae70daf8056b5a85001f9da8))
* **realtime:** attach a change's models to the table the change happened in ([#1156](https://github.com/supabase/supabase-csharp/issues/1156)) ([cfa6e78](https://github.com/supabase/supabase-csharp/commit/cfa6e782a463ab60c723a764aab59894a4687b0a))
* **storage:** set a header on every request of the storage client or a file API ([#1150](https://github.com/supabase/supabase-csharp/issues/1150)) ([22fa9ce](https://github.com/supabase/supabase-csharp/commit/22fa9ce7a8a7d91a2d2e2036f78a0c7c9be9ac5c))


### Bug Fixes

* **auth:** expire a restored session with its token ([#1180](https://github.com/supabase/supabase-csharp/issues/1180)) ([531d526](https://github.com/supabase/supabase-csharp/commit/531d52668ee3d62620be87e42bf2ecde527c13ea))
* **auth:** mark AdminClient.Update obsolete ([#1128](https://github.com/supabase/supabase-csharp/issues/1128)) ([b9b9865](https://github.com/supabase/supabase-csharp/commit/b9b9865f883876336f236f2827cbd092ab9f537f))
* **auth:** prevent stale session updates after MFA or identity linking ([#1178](https://github.com/supabase/supabase-csharp/issues/1178)) ([9050db5](https://github.com/supabase/supabase-csharp/commit/9050db5c8e858836ceaf7c8f2f348960fde9dd12))
* **core:** ask for compressed responses ([#1162](https://github.com/supabase/supabase-csharp/issues/1162)) ([afae7b8](https://github.com/supabase/supabase-csharp/commit/afae7b89d53afad6e8f1fc369e105def2c0d677c))
* **postgrest:** accept double, decimal, Guid, enum and time criteria in Filter ([#1148](https://github.com/supabase/supabase-csharp/issues/1148)) ([983d41f](https://github.com/supabase/supabase-csharp/commit/983d41f2478b50debebc83269181bcd193da9f4c))
* **postgrest:** attach returned models to the table's own URL ([#1154](https://github.com/supabase/supabase-csharp/issues/1154)) ([9df7cf5](https://github.com/supabase/supabase-csharp/commit/9df7cf5f613c2dd6e12c1a2f1f2f0dbae9b29600))
* **postgrest:** keep the caller's Prefer header ([#1155](https://github.com/supabase/supabase-csharp/issues/1155)) ([54d9d8f](https://github.com/supabase/supabase-csharp/commit/54d9d8f12f3317fec6ce0447f0e751cecc2037e2))
* **postgrest:** keep the join type of a nested reference ([#1167](https://github.com/supabase/supabase-csharp/issues/1167)) ([7dee9ab](https://github.com/supabase/supabase-csharp/commit/7dee9ab6822202575109d184f6cc7a475744a6b0))
* **postgrest:** negate a typed QueryFilter in Not instead of dropping it ([#1152](https://github.com/supabase/supabase-csharp/issues/1152)) ([2628f04](https://github.com/supabase/supabase-csharp/commit/2628f04ad7009f43ee0950d1261190c0eba75dd1))
* **postgrest:** quote grouped filter values that hold logic-tree delimiters ([#1151](https://github.com/supabase/supabase-csharp/issues/1151)) ([0a4048a](https://github.com/supabase/supabase-csharp/commit/0a4048a52433c213e233c86f3550a24986aebeca))
* **postgrest:** read a hand-built ModeledResponse without a request ([#1142](https://github.com/supabase/supabase-csharp/issues/1142)) ([b3eb23f](https://github.com/supabase/supabase-csharp/commit/b3eb23fdba43168f229fa5466316f63a0cf1e92b))
* **postgrest:** reject a non-range Adjacent criterion instead of dropping the filter ([#1149](https://github.com/supabase/supabase-csharp/issues/1149)) ([9cedaf7](https://github.com/supabase/supabase-csharp/commit/9cedaf7d1115ff10ae38e24486b16b10b5c78b1f))
* **postgrest:** send DateOnly and TimeOnly filter values in ISO form ([#1153](https://github.com/supabase/supabase-csharp/issues/1153)) ([987e851](https://github.com/supabase/supabase-csharp/commit/987e851498baeaaed1ccb91d2f3474576ec7f449))
* **postgrest:** send filter values in the invariant culture ([#1146](https://github.com/supabase/supabase-csharp/issues/1146)) ([d105538](https://github.com/supabase/supabase-csharp/commit/d1055383b78ba7d699acdc05efd28a73b0f52f48))
* **realtime:** keep the newer channel when an old one is removed ([#1181](https://github.com/supabase/supabase-csharp/issues/1181)) ([280da7f](https://github.com/supabase/supabase-csharp/commit/280da7ff43cb98d6c51f8f2b734f5a637f0be2b4))
* **storage:** keep the bucket size limit on update ([#1160](https://github.com/supabase/supabase-csharp/issues/1160)) ([937abae](https://github.com/supabase/supabase-csharp/commit/937abae1813c68858ead22235c79f4539da98ec8))
* **storage:** update a file with PUT ([#1159](https://github.com/supabase/supabase-csharp/issues/1159)) ([a20d543](https://github.com/supabase/supabase-csharp/commit/a20d5433371d070dec332cd48dd9ee657cc8f1fa))
* **storage:** upload to a signed URL with PUT ([#1141](https://github.com/supabase/supabase-csharp/issues/1141)) ([8e1c9b6](https://github.com/supabase/supabase-csharp/commit/8e1c9b6c57bcbf05dbe46d0f542fc2dca148f359))

## [8.17.0](https://github.com/supabase/supabase-csharp/compare/v8.16.0...v8.17.0) (2026-12-09)


### Features

* **auth:** cancel a stateless request in flight ([#1113](https://github.com/supabase/supabase-csharp/issues/1113)) ([aad0a7f](https://github.com/supabase/supabase-csharp/commit/aad0a7f307cb44cd9c437bdad05f12fa7bb77b00))
* **auth:** cancel an admin request in flight ([#1118](https://github.com/supabase/supabase-csharp/issues/1118)) ([3412889](https://github.com/supabase/supabase-csharp/commit/3412889a03a744099d2bfb06eeedec8898ccc925))
* **postgrest:** call a database function from a typed function call ([#1105](https://github.com/supabase/supabase-csharp/issues/1105)) ([87e1a58](https://github.com/supabase/supabase-csharp/commit/87e1a580eb031882644bd2eebed517f4c0206d6c))
* **postgrest:** generate typed calls of the database functions with supabase-typegen ([#1112](https://github.com/supabase/supabase-csharp/issues/1112)) ([424407d](https://github.com/supabase/supabase-csharp/commit/424407dea07d1da480ca10e968a751d1af986fb0))
* **postgrest:** generate typed models of the database schema with supabase-typegen ([#1108](https://github.com/supabase/supabase-csharp/issues/1108)) ([32bc3e2](https://github.com/supabase/supabase-csharp/commit/32bc3e2bdb192023dd201c6f9025c811a5c06bef))
* **postgrest:** narrow the columns read from each row of a to-many relation ([#1104](https://github.com/supabase/supabase-csharp/issues/1104)) ([a5d7fc6](https://github.com/supabase/supabase-csharp/commit/a5d7fc697abba6e9e82684dd3e5adee3cb913600))
* **postgrest:** write the database server's time from the generated insert and update records ([#1114](https://github.com/supabase/supabase-csharp/issues/1114)) ([665c287](https://github.com/supabase/supabase-csharp/commit/665c28786d78f67a352fd1630f00a0d52d8f0a8e))
* **postgrest:** write the database server's time into a date or time column ([#1106](https://github.com/supabase/supabase-csharp/issues/1106)) ([b8cfbc4](https://github.com/supabase/supabase-csharp/commit/b8cfbc4f9e4f1ee3d85b2a10d9b6221f535a5c55))
* **realtime:** hear the server's system messages and ask for replication ready ([#1119](https://github.com/supabase/supabase-csharp/issues/1119)) ([88be294](https://github.com/supabase/supabase-csharp/commit/88be294d01167b67c0a0847ff8c4444b206a1702))
* run the SDK on single-threaded hosts such as Unity WebGL ([#1110](https://github.com/supabase/supabase-csharp/issues/1110)) ([52147a0](https://github.com/supabase/supabase-csharp/commit/52147a0c9ac757ae7fe1326bf4d463d4b2e15fc8))
* **storage:** retry downloads that fail transiently ([#1100](https://github.com/supabase/supabase-csharp/issues/1100)) ([987aba3](https://github.com/supabase/supabase-csharp/commit/987aba3469f571a4ac00be8055142458a22327dc))


### Bug Fixes

* **auth:** send a secret key as apikey on admin calls ([#1111](https://github.com/supabase/supabase-csharp/issues/1111)) ([c627f37](https://github.com/supabase/supabase-csharp/commit/c627f37991e37f0639eb5753185feadf8814747b))

## [8.16.0](https://github.com/supabase/supabase-csharp/compare/v8.15.0...v8.16.0) (2026-12-07)


### Features

* **auth:** add the OAuth server operations ([#1058](https://github.com/supabase/supabase-csharp/issues/1058)) ([e3fd3d1](https://github.com/supabase/supabase-csharp/commit/e3fd3d11099bdafd7600fdd0bad5cce941f8320f))
* **auth:** refresh a session with only the refresh token ([#1014](https://github.com/supabase/supabase-csharp/issues/1014)) ([a0804c1](https://github.com/supabase/supabase-csharp/commit/a0804c1cd0c382391d526eae0ccd98e8af7ffb41))
* **auth:** refresh the client's session with only the refresh token ([#1096](https://github.com/supabase/supabase-csharp/issues/1096)) ([5d76e4d](https://github.com/supabase/supabase-csharp/commit/5d76e4d965e5f974a44b15ab301138ce00e03682))
* **postgrest:** apply a raw PostgREST filter ([#1010](https://github.com/supabase/supabase-csharp/issues/1010)) ([b7b41c6](https://github.com/supabase/supabase-csharp/commit/b7b41c619ae33127a7a911c551460e370220ca0a))
* **postgrest:** chain filters and modifiers on a database function call ([#1001](https://github.com/supabase/supabase-csharp/issues/1001)) ([b22c176](https://github.com/supabase/supabase-csharp/commit/b22c176357d22d5733e50fb6c02a2ffe19aac42a))
* **postgrest:** embed related rows with a typed builder ([#1004](https://github.com/supabase/supabase-csharp/issues/1004)) ([45adcfb](https://github.com/supabase/supabase-csharp/commit/45adcfbd7cd4814c3d1d61106d7abbe11a48c05b))
* **postgrest:** filter rows matching a regular expression ([#1007](https://github.com/supabase/supabase-csharp/issues/1007)) ([fb810d8](https://github.com/supabase/supabase-csharp/commit/fb810d882419ae1f1263168f3783de4b629fe804))
* **postgrest:** filter rows matching a regular expression, ignoring case ([#1008](https://github.com/supabase/supabase-csharp/issues/1008)) ([1a99dfd](https://github.com/supabase/supabase-csharp/commit/1a99dfd9aaecf2841e7fe72dee99ffe9c4ab3470))
* **postgrest:** filter rows matching all of several patterns ([#991](https://github.com/supabase/supabase-csharp/issues/991)) ([63488af](https://github.com/supabase/supabase-csharp/commit/63488af27f8e96b9ae14d2a9e5036de8f4e008b9))
* **postgrest:** filter rows matching all of several patterns, ignoring case ([#993](https://github.com/supabase/supabase-csharp/issues/993)) ([3fb3cc2](https://github.com/supabase/supabase-csharp/commit/3fb3cc23349becb88a714b8bacbf3b92666ea9e8))
* **postgrest:** filter rows matching any of several patterns ([#989](https://github.com/supabase/supabase-csharp/issues/989)) ([f4d1828](https://github.com/supabase/supabase-csharp/commit/f4d1828f01cb4d53a1ace49f275d48a7b211f1eb))
* **postgrest:** filter rows matching any of several patterns, ignoring case ([#992](https://github.com/supabase/supabase-csharp/issues/992)) ([0b63203](https://github.com/supabase/supabase-csharp/commit/0b632035f8056eaaec04a7b9da1df1e51dbab6c3))
* **postgrest:** filter rows whose column is distinct from a value ([#1009](https://github.com/supabase/supabase-csharp/issues/1009)) ([bf14f6f](https://github.com/supabase/supabase-csharp/commit/bf14f6fe575e42d251cc89ad61e2c21960304020))
* **postgrest:** query a table in the schema its model declares ([#1030](https://github.com/supabase/supabase-csharp/issues/1030)) ([e99dffd](https://github.com/supabase/supabase-csharp/commit/e99dffdf5c77b3d887ee6eb8174748adc2f896d0))
* **postgrest:** read rows narrowed to a selection ([#1025](https://github.com/supabase/supabase-csharp/issues/1025)) ([9b6c2a9](https://github.com/supabase/supabase-csharp/commit/9b6c2a9c930a3559b98cc8038eb10835c1978080))
* **postgrest:** renew a rejected access token from its callback and send the request again ([#1028](https://github.com/supabase/supabase-csharp/issues/1028)) ([8165223](https://github.com/supabase/supabase-csharp/commit/8165223cdef7644aa88796c03807a8421ace1d26))
* **postgrest:** report an embed without a relationship as UndefinedRelationship ([#1031](https://github.com/supabase/supabase-csharp/issues/1031)) ([45d3d36](https://github.com/supabase/supabase-csharp/commit/45d3d362ad766b7530e629c7e37139488c536a18))
* **postgrest:** report the schema a table's requests target ([6075bf4](https://github.com/supabase/supabase-csharp/commit/6075bf4cd43f280666dac95ee2c616d30ccbd1ca))
* **postgrest:** retry reads that fail transiently, with backoff ([#1016](https://github.com/supabase/supabase-csharp/issues/1016)) ([07c917e](https://github.com/supabase/supabase-csharp/commit/07c917e195b425413222e8203459b3c083a68169))
* **postgrest:** run requests as a user from a client scoped to their access token ([#1024](https://github.com/supabase/supabase-csharp/issues/1024)) ([b942bd8](https://github.com/supabase/supabase-csharp/commit/b942bd87214854ddccd4d201607ca8b0d56f5747))
* **postgrest:** target another schema from a derived client ([#1022](https://github.com/supabase/supabase-csharp/issues/1022)) ([39bcf46](https://github.com/supabase/supabase-csharp/commit/39bcf465de2bf21b542038472e140ede1eab04ed))
* **postgrest:** write rows from values that set only some columns ([#1039](https://github.com/supabase/supabase-csharp/issues/1039)) ([8662227](https://github.com/supabase/supabase-csharp/commit/86622277b7687de5223bbdfdf7fa289f8df87199))
* read the trace id of a failed request and turn trace origination off ([#1082](https://github.com/supabase/supabase-csharp/issues/1082)) ([40dc2f2](https://github.com/supabase/supabase-csharp/commit/40dc2f281f25e8da22d51e828fce2251c5c49ac0))
* **realtime:** propagate trace context on HTTP broadcasts ([#1087](https://github.com/supabase/supabase-csharp/issues/1087)) ([f053730](https://github.com/supabase/supabase-csharp/commit/f053730a9764dc266b7cd7d38d60ea3c9751324d))
* **realtime:** read the trace id of a rejected HTTP broadcast from RealtimeException ([#1089](https://github.com/supabase/supabase-csharp/issues/1089)) ([61bdd7d](https://github.com/supabase/supabase-csharp/commit/61bdd7da9cd907e4aa2f4241df9b89003d4a9695))
* **realtime:** send HTTP broadcasts through the caller's HttpClient ([#1081](https://github.com/supabase/supabase-csharp/issues/1081)) ([aad6bbe](https://github.com/supabase/supabase-csharp/commit/aad6bbe6e6b8258bd8e6e2113e83243f643850d0))
* **storage:** cancel a request in flight ([#1066](https://github.com/supabase/supabase-csharp/issues/1066)) ([63ffab8](https://github.com/supabase/supabase-csharp/commit/63ffab854640a9acdf846e550186ebfab75a7587))
* **storage:** delete a specific version of a file ([#1046](https://github.com/supabase/supabase-csharp/issues/1046)) ([6062217](https://github.com/supabase/supabase-csharp/commit/6062217cdca48774ec702cdbfafdcc77458f5019))
* **storage:** download a file as a stream ([#1062](https://github.com/supabase/supabase-csharp/issues/1062)) ([8fea5a9](https://github.com/supabase/supabase-csharp/commit/8fea5a9946f7ac73d784a19d3b9ee02fe403a7b8))
* **storage:** parity exists route ([#821](https://github.com/supabase/supabase-csharp/issues/821)) ([4b9d77c](https://github.com/supabase/supabase-csharp/commit/4b9d77c4da7386a9bcfbc9f67295c016afde0df2))
* **storage:** report how many bytes an upload or a download has moved ([#1072](https://github.com/supabase/supabase-csharp/issues/1072)) ([4b45bb1](https://github.com/supabase/supabase-csharp/commit/4b45bb12e7bd65f04e0bd8f560172405da76d613))
* **storage:** retrieve the details of a specific version of a file ([#1019](https://github.com/supabase/supabase-csharp/issues/1019)) ([ea87098](https://github.com/supabase/supabase-csharp/commit/ea8709848452ac43869f6b23a1fcf651ba2e628d))
* **storage:** retry reads that fail transiently, with backoff ([#1080](https://github.com/supabase/supabase-csharp/issues/1080)) ([50df501](https://github.com/supabase/supabase-csharp/commit/50df50116a762a90ac87c3f9b60e24252e49747e))
* **storage:** source version id on move and copy  ([#941](https://github.com/supabase/supabase-csharp/issues/941)) ([505c807](https://github.com/supabase/supabase-csharp/commit/505c807ccd5184b9e4de8e5c3117290d086bebe2))
* **storage:** upload a large file in chunks that can be paused, resumed and recovered ([#1076](https://github.com/supabase/supabase-csharp/issues/1076)) ([42a5a7f](https://github.com/supabase/supabase-csharp/commit/42a5a7fd1f69f1b79e38dc1975d92196c4349a68))


### Bug Fixes

* **auth:** read the OAuth consent scopes as a list and the user id as a Guid ([#1095](https://github.com/supabase/supabase-csharp/issues/1095)) ([dd78798](https://github.com/supabase/supabase-csharp/commit/dd78798e1c602921e2e89fece4ff969ff10fc817))
* avoid startup HttpClients and background-thread work ([#923](https://github.com/supabase/supabase-csharp/issues/923)) ([2107903](https://github.com/supabase/supabase-csharp/commit/21079033493f57a07c06d0a1c244bc7273ef40d9))
* **core:** send W3C baggage on every runtime, whatever propagator the app configured ([#965](https://github.com/supabase/supabase-csharp/issues/965)) ([8ea981b](https://github.com/supabase/supabase-csharp/commit/8ea981bd53c5ba502203446d784b1ba963f64f8a))
* **postgrest:** count rows in the configured schema ([#1021](https://github.com/supabase/supabase-csharp/issues/1021)) ([71eb62e](https://github.com/supabase/supabase-csharp/commit/71eb62ee33a351e681c87b5d3edaa0f5444b0520))
* **postgrest:** keep the cache of a table separate per schema ([#1029](https://github.com/supabase/supabase-csharp/issues/1029)) ([5706729](https://github.com/supabase/supabase-csharp/commit/5706729fdfc392d1af96b55740985442d7eac149))
* **postgrest:** name the lowercase diagnostics source in the obsolete debug handler messages ([#1088](https://github.com/supabase/supabase-csharp/issues/1088)) ([40f928e](https://github.com/supabase/supabase-csharp/commit/40f928e0ce98252c3a08fbc12d13b36f99524b4c))
* **postgrest:** stop sending the API key in the query string ([#1036](https://github.com/supabase/supabase-csharp/issues/1036)) ([6a7938e](https://github.com/supabase/supabase-csharp/commit/6a7938e500153f881e329ed95192b207e59117c3))
* **realtime:** send HTTP broadcasts through SupabaseOptions.Proxy ([#1086](https://github.com/supabase/supabase-csharp/issues/1086)) ([bf78c5e](https://github.com/supabase/supabase-csharp/commit/bf78c5ecc66f2bb34624e925fa3fda182e3edd69))
* record a client span and a duration per retry attempt ([#1085](https://github.com/supabase/supabase-csharp/issues/1085)) ([73a4ae0](https://github.com/supabase/supabase-csharp/commit/73a4ae09e3f27ab82f516be5edec6ff8c1ea83ba))
* single thread hosts can hang ([#1032](https://github.com/supabase/supabase-csharp/issues/1032)) ([18b0c51](https://github.com/supabase/supabase-csharp/commit/18b0c5157756b43f39a2a0f43beb545ee7fa055b))
* **storage:** close the local file after a failed upload ([#1067](https://github.com/supabase/supabase-csharp/issues/1067)) ([e186514](https://github.com/supabase/supabase-csharp/commit/e186514a405e89caf096ba91f29afac929835a08))
* **storage:** make the options of the new download members optional ([#1092](https://github.com/supabase/supabase-csharp/issues/1092)) ([d92b7ee](https://github.com/supabase/supabase-csharp/commit/d92b7ee26e6d91e6cace71e9830f7f0e1253d3fc))
* **storage:** name the parameters of the new Async members the same on the interface and the client ([#1091](https://github.com/supabase/supabase-csharp/issues/1091)) ([8ccbc40](https://github.com/supabase/supabase-csharp/commit/8ccbc406b0d3b02207480d21c288a77d6564ac6f))
* **storage:** render the image when downloading bytes with transform options ([#1063](https://github.com/supabase/supabase-csharp/issues/1063)) ([fb2219e](https://github.com/supabase/supabase-csharp/commit/fb2219eebfd2801fea5015ded8a3510b542d2b38))
* **supabase:** keep a developer-set Authorization header on the Realtime handshake ([#1055](https://github.com/supabase/supabase-csharp/issues/1055)) ([b32c826](https://github.com/supabase/supabase-csharp/commit/b32c8261e693b6f07f98f81807ae8c7ea7355df5))
* **supabase:** subscribe to changes in the table's schema ([6075bf4](https://github.com/supabase/supabase-csharp/commit/6075bf4cd43f280666dac95ee2c616d30ccbd1ca))

## [8.15.0](https://github.com/supabase/supabase-csharp/compare/v8.14.0...v8.15.0) (2026-11-30)


### Features

* add an injectable TimeProvider for SDK timers, delays and timeouts ([#844](https://github.com/supabase/supabase-csharp/issues/844)) ([7741105](https://github.com/supabase/supabase-csharp/commit/77411059e27a37dc6e9cdd5b07924cb595b41119))
* **observability:** record http.client.request.duration and log under lowercase names in every client ([#916](https://github.com/supabase/supabase-csharp/issues/916)) ([c34daa4](https://github.com/supabase/supabase-csharp/commit/c34daa4ac5ad653cd0c8426dde52db33edfc20b3))
* **observability:** use lowercase source names for Auth, Storage and Functions ([#842](https://github.com/supabase/supabase-csharp/issues/842)) ([5a82982](https://github.com/supabase/supabase-csharp/commit/5a82982cfc360dca9f6598f467ebf49ea6ea5cbf))
* **postgrest:** align client span and metric with the Supabase OTel contract ([#840](https://github.com/supabase/supabase-csharp/issues/840)) ([29d5281](https://github.com/supabase/supabase-csharp/commit/29d5281608e99591f7ddd1cffb329e194a23fc44))
* **postgrest:** get the execution plan of a read with ExplainAsync ([#929](https://github.com/supabase/supabase-csharp/issues/929)) ([6dff63a](https://github.com/supabase/supabase-csharp/commit/6dff63a17d59ff565b47bc30a30b80b80cb71c52))
* **postgrest:** read the rows of a query as CSV with GetCsvAsync ([#928](https://github.com/supabase/supabase-csharp/issues/928)) ([2e0a0f1](https://github.com/supabase/supabase-csharp/commit/2e0a0f15c0fb2e83018ea39ad3752a52153f37a9))
* **postgrest:** read the rows of a query as GeoJSON features with GetGeoJsonAsync ([#935](https://github.com/supabase/supabase-csharp/issues/935)) ([5562daf](https://github.com/supabase/supabase-csharp/commit/5562daf21247d1f4f379281d0e1dccb6c1d2579f))
* **postgrest:** run a request as a dry run that rolls its changes back ([#930](https://github.com/supabase/supabase-csharp/issues/930)) ([8070e80](https://github.com/supabase/supabase-csharp/commit/8070e80e06ec630108564a49c5bbc5e545673aa1))
* **realtime:** store a broadcast for replay ([#850](https://github.com/supabase/supabase-csharp/issues/850)) ([3dfbef1](https://github.com/supabase/supabase-csharp/commit/3dfbef15177c5270631bc275498f7b5d9c70f316))
* **realtime:** wait for the postgres_changes listeners when joining a channel ([#942](https://github.com/supabase/supabase-csharp/issues/942)) ([c32d984](https://github.com/supabase/supabase-csharp/commit/c32d984c1f9e49a188bcd3a2524dc3603f384088))
* **storage:** check whether an Iceberg namespace exists ([#883](https://github.com/supabase/supabase-csharp/issues/883)) ([c5dca01](https://github.com/supabase/supabase-csharp/commit/c5dca016769832d13d620c1f8fc0b2862640f694))
* **storage:** check whether an Iceberg table exists ([#899](https://github.com/supabase/supabase-csharp/issues/899)) ([425bb99](https://github.com/supabase/supabase-csharp/commit/425bb99393cb8fe125b4fb7404f2ac0fdc192c46))
* **storage:** commit a new schema or partition spec to an Iceberg table ([#906](https://github.com/supabase/supabase-csharp/issues/906)) ([71741f6](https://github.com/supabase/supabase-csharp/commit/71741f66b4cc0e7fdbc4d506301bc264b3d0a735))
* **storage:** create a vector bucket ([#874](https://github.com/supabase/supabase-csharp/issues/874)) ([b8073a6](https://github.com/supabase/supabase-csharp/commit/b8073a680da2fdb681ffe576d1f6049e8d5f04f3))
* **storage:** create a vector index ([#845](https://github.com/supabase/supabase-csharp/issues/845)) ([bca2104](https://github.com/supabase/supabase-csharp/commit/bca2104382231612fc144c2ed17b0d00aa7a9442))
* **storage:** create an analytics bucket ([#848](https://github.com/supabase/supabase-csharp/issues/848)) ([1298798](https://github.com/supabase/supabase-csharp/commit/1298798614f7b1c8be0cc672d843eaf4cd600927))
* **storage:** create an Iceberg namespace ([#887](https://github.com/supabase/supabase-csharp/issues/887)) ([e901aad](https://github.com/supabase/supabase-csharp/commit/e901aad7643cecc68b660fb8025c06ebb333b1c2))
* **storage:** create an Iceberg table in an analytics bucket ([#895](https://github.com/supabase/supabase-csharp/issues/895)) ([0e58c3d](https://github.com/supabase/supabase-csharp/commit/0e58c3dcd1f299cd6daae0877be8da322084c6fb))
* **storage:** delete a bucket lifecycle policy ([#852](https://github.com/supabase/supabase-csharp/issues/852)) ([daa64be](https://github.com/supabase/supabase-csharp/commit/daa64be2325c2fc9df75747fa9415e723b426f2a))
* **storage:** delete a vector bucket ([#830](https://github.com/supabase/supabase-csharp/issues/830)) ([6e798fb](https://github.com/supabase/supabase-csharp/commit/6e798fb0ec9b58c9b9e56a5b991e6034b8199eb1))
* **storage:** delete a vector index ([#836](https://github.com/supabase/supabase-csharp/issues/836)) ([3308c10](https://github.com/supabase/supabase-csharp/commit/3308c1089deddb338bb25d39e73058f11949c95f))
* **storage:** delete an analytics bucket ([#829](https://github.com/supabase/supabase-csharp/issues/829)) ([fab777e](https://github.com/supabase/supabase-csharp/commit/fab777ec8614f7deaaa063fc88225044e64d43d7))
* **storage:** delete an Iceberg namespace ([#885](https://github.com/supabase/supabase-csharp/issues/885)) ([16ce7d4](https://github.com/supabase/supabase-csharp/commit/16ce7d442df3f50de10982b13025dce4eef3233f))
* **storage:** delete an Iceberg table ([#900](https://github.com/supabase/supabase-csharp/issues/900)) ([8b391a8](https://github.com/supabase/supabase-csharp/commit/8b391a893c884bb44477e46174a4a6612cab70a7))
* **storage:** delete vectors by key from a vector index ([#858](https://github.com/supabase/supabase-csharp/issues/858)) ([094e7b4](https://github.com/supabase/supabase-csharp/commit/094e7b40588842ec46b5d7e69d0bd7f803d9ffcf))
* **storage:** download a specific version of a file ([#940](https://github.com/supabase/supabase-csharp/issues/940)) ([5863afa](https://github.com/supabase/supabase-csharp/commit/5863afac075d8979a1fbfe35b063adc535da61f1))
* **storage:** expose the data type of a stored vector ([#869](https://github.com/supabase/supabase-csharp/issues/869)) ([f8e2ffa](https://github.com/supabase/supabase-csharp/commit/f8e2ffa8f98ca5f47d253287f03539d0283f324f))
* **storage:** get a bucket lifecycle policy ([#890](https://github.com/supabase/supabase-csharp/issues/890)) ([e60dd50](https://github.com/supabase/supabase-csharp/commit/e60dd5030db21bd37d6ba89bbf11d7ea8ec4bf84))
* **storage:** get a vector index ([#860](https://github.com/supabase/supabase-csharp/issues/860)) ([b32f380](https://github.com/supabase/supabase-csharp/commit/b32f38071ae899c9cbad2c7b74bfb7c87b0956f3))
* **storage:** get vectors by key from a vector index ([#863](https://github.com/supabase/supabase-csharp/issues/863)) ([b2508d2](https://github.com/supabase/supabase-csharp/commit/b2508d2ad05fee1beec33acf82500d0eac96b389))
* **storage:** list analytics buckets ([#856](https://github.com/supabase/supabase-csharp/issues/856)) ([5e648b2](https://github.com/supabase/supabase-csharp/commit/5e648b2fec3f1769efaafe392c13aee187454794))
* **storage:** list the namespaces of an analytics bucket ([#888](https://github.com/supabase/supabase-csharp/issues/888)) ([52783f7](https://github.com/supabase/supabase-csharp/commit/52783f7992fc94a2e4f687e8685f0b88035ddb40))
* **storage:** list the tables of an Iceberg namespace ([#905](https://github.com/supabase/supabase-csharp/issues/905)) ([2838485](https://github.com/supabase/supabase-csharp/commit/2838485dd2c273e3455298d8bd181b8b0ab78d4e))
* **storage:** list the vector indexes of a bucket ([#862](https://github.com/supabase/supabase-csharp/issues/862)) ([f47fe08](https://github.com/supabase/supabase-csharp/commit/f47fe08a0d538c56c0d2f5dcd77cc5b31022e3b5))
* **storage:** list the vectors of a vector index ([#866](https://github.com/supabase/supabase-csharp/issues/866)) ([26bf397](https://github.com/supabase/supabase-csharp/commit/26bf39725a9027e7109909269b5a3f002e182bae))
* **storage:** list the versions and delete markers of files ([#939](https://github.com/supabase/supabase-csharp/issues/939)) ([6041c14](https://github.com/supabase/supabase-csharp/commit/6041c144fa55553163ec69bb98bff1d9d12db4f2))
* **storage:** list vector buckets ([#875](https://github.com/supabase/supabase-csharp/issues/875)) ([2364a21](https://github.com/supabase/supabase-csharp/commit/2364a215892ec6c50c6b7d69caf5e4ca5680cf97))
* **storage:** load an Iceberg namespace with its properties ([#921](https://github.com/supabase/supabase-csharp/issues/921)) ([b269f83](https://github.com/supabase/supabase-csharp/commit/b269f83474363224449bbfc0248f85aca60cbc06))
* **storage:** load the metadata of an Iceberg table ([#897](https://github.com/supabase/supabase-csharp/issues/897)) ([2b237c3](https://github.com/supabase/supabase-csharp/commit/2b237c32b8c1955feaa16e2f84e62a29659410a6))
* **storage:** put vectors into a vector index ([#876](https://github.com/supabase/supabase-csharp/issues/876)) ([2eece17](https://github.com/supabase/supabase-csharp/commit/2eece174a6daed8e60700beb069856e7133a0c51))
* **storage:** query a vector index for similar vectors ([#877](https://github.com/supabase/supabase-csharp/issues/877)) ([831cb5a](https://github.com/supabase/supabase-csharp/commit/831cb5ad10661d1ce6d34eadc9b404957d4b5e42))
* **storage:** retrieve the metadata of a vector bucket ([#926](https://github.com/supabase/supabase-csharp/issues/926)) ([30e6152](https://github.com/supabase/supabase-csharp/commit/30e61520f4d39100a6158e57643acd500e645d2c))
* **storage:** scan a vector index in parallel segments ([#878](https://github.com/supabase/supabase-csharp/issues/878)) ([52a474b](https://github.com/supabase/supabase-csharp/commit/52a474bc224de6d486322074c0f113c9e2ca1b46))
* **storage:** scope vector operations to an index ([#847](https://github.com/supabase/supabase-csharp/issues/847)) ([b550435](https://github.com/supabase/supabase-csharp/commit/b550435ab0a9514b6925584af60522ac7c6fb7c5))
* **storage:** set and read the versioning status of a bucket ([#924](https://github.com/supabase/supabase-csharp/issues/924)) ([d493346](https://github.com/supabase/supabase-csharp/commit/d4933462937b2602ac9c20f0d2a7d24f784587de))
* **storage:** update a bucket lifecycle policy ([#904](https://github.com/supabase/supabase-csharp/issues/904)) ([1ffb83f](https://github.com/supabase/supabase-csharp/commit/1ffb83fc7cf27f665c1d248d2210db34452654b6))
* **supabase:** identify the SDK and its environment in a structured X-Client-Info header ([#937](https://github.com/supabase/supabase-csharp/issues/937)) ([1d5715d](https://github.com/supabase/supabase-csharp/commit/1d5715dd923112766f81253006e40bcdf1918442))


### Bug Fixes

* **postgrest:** report missing functions and tables under the right failure reason ([#931](https://github.com/supabase/supabase-csharp/issues/931)) ([3186284](https://github.com/supabase/supabase-csharp/commit/318628446bb3c932453f3e61709c336e452d020e))
* **storage:** document the error codes the vector service sends ([#870](https://github.com/supabase/supabase-csharp/issues/870)) ([d047649](https://github.com/supabase/supabase-csharp/commit/d0476498c06f90de274a6500c0a63025192d21bb))
* **storage:** encode object keys in request URLs ([#892](https://github.com/supabase/supabase-csharp/issues/892)) ([5f60d16](https://github.com/supabase/supabase-csharp/commit/5f60d1685cd939a7074caa9473f55cf6becb2cdc))
* **storage:** expose the Iceberg error type as the exception code ([#882](https://github.com/supabase/supabase-csharp/issues/882)) ([607f841](https://github.com/supabase/supabase-csharp/commit/607f841f31565ea5f8f8bf070102febcf4d8ea3c))
* **storage:** keep the metadata of a resumable upload from a local file ([#891](https://github.com/supabase/supabase-csharp/issues/891)) ([6594f0c](https://github.com/supabase/supabase-csharp/commit/6594f0cf16881691fe47cabac69d64012e4e8b62))
* **storage:** never resume on the caller's context when reading a response ([#868](https://github.com/supabase/supabase-csharp/issues/868)) ([6fba8b1](https://github.com/supabase/supabase-csharp/commit/6fba8b175422d9345de272091e9091915fc79810))
* **storage:** replace the local file on download ([#851](https://github.com/supabase/supabase-csharp/issues/851)) ([6c6e450](https://github.com/supabase/supabase-csharp/commit/6c6e450fb416f243cb3216d17fbc5b6f35a7cc79))
* **storage:** return no vectors when the get response omits them ([#871](https://github.com/supabase/supabase-csharp/issues/871)) ([17abfb6](https://github.com/supabase/supabase-csharp/commit/17abfb6c11e76edd9ac761495188eb7bc172ecbd))
* **storage:** send the cache control of a resumable upload in its metadata ([#920](https://github.com/supabase/supabase-csharp/issues/920)) ([7064d0f](https://github.com/supabase/supabase-csharp/commit/7064d0fc92909f8c27d4ecf18f6023edac728bd0))

## [8.14.0](https://github.com/supabase/supabase-csharp/compare/v8.13.0...v8.14.0) (2026-11-23)


### Features

* **core:** originate a trace context when no trace is active ([#815](https://github.com/supabase/supabase-csharp/issues/815)) ([9f05773](https://github.com/supabase/supabase-csharp/commit/9f057737a92851897fcc2b1d1ac1aa8cd757f819))
* **realtime:** select protocol 2.0.0 and broadcast bytes ([#814](https://github.com/supabase/supabase-csharp/issues/814)) ([b2a45b5](https://github.com/supabase/supabase-csharp/commit/b2a45b5ce275609fd71d6f7fc0db8da8a5b92fb2))
* **storage:** claim auto_retry through ClientOptions.Retry ([#823](https://github.com/supabase/supabase-csharp/issues/823)) ([49c0bb3](https://github.com/supabase/supabase-csharp/commit/49c0bb36b74a50a98449bb5a698b3455c77ecebf))
* **storage:** purge the CDN cache of the whole project ([#822](https://github.com/supabase/supabase-csharp/issues/822)) ([544daa6](https://github.com/supabase/supabase-csharp/commit/544daa686945a35ced247853e16d3adc76842902))


### Bug Fixes

* **realtime:** do not drop a message that arrives before the first heartbeat ([#820](https://github.com/supabase/supabase-csharp/issues/820)) ([8758db3](https://github.com/supabase/supabase-csharp/commit/8758db3aa4788a69853f21aa1a0bf9e186941734))
* **realtime:** Send completes when the reply is already in ([#817](https://github.com/supabase/supabase-csharp/issues/817)) ([a0d26ea](https://github.com/supabase/supabase-csharp/commit/a0d26ea4d781869d9c0bc703049133dca2258bd9))
* **realtime:** Send returns false on an error reply ([#816](https://github.com/supabase/supabase-csharp/issues/816)) ([76134e3](https://github.com/supabase/supabase-csharp/commit/76134e3aa589ff687ce8940416e74ade9c1ec7d1))

## [8.13.0](https://github.com/supabase/supabase-csharp/compare/v8.12.0...v8.13.0) (2026-11-19)


### Features

* **auth:** delete an OAuth client as an admin ([#784](https://github.com/supabase/supabase-csharp/issues/784)) ([7149a48](https://github.com/supabase/supabase-csharp/commit/7149a48c65c7519ea26764fc8a770c86fb50daf8))
* **auth:** disable session persistence with SessionPersistence.Disabled ([#761](https://github.com/supabase/supabase-csharp/issues/761)) ([cf8b6d3](https://github.com/supabase/supabase-csharp/commit/cf8b6d3394f2c5013a6038bb825cb4cfc1464281))
* **auth:** list OAuth clients as an admin ([#789](https://github.com/supabase/supabase-csharp/issues/789)) ([abff936](https://github.com/supabase/supabase-csharp/commit/abff936fe84b91624ee47992ae285f3a9fd4bd30))
* **auth:** read an OAuth client as an admin ([#791](https://github.com/supabase/supabase-csharp/issues/791)) ([da79909](https://github.com/supabase/supabase-csharp/commit/da799094343edc90115ee81777a536717041df76))
* **auth:** regenerate an OAuth client secret as an admin ([#788](https://github.com/supabase/supabase-csharp/issues/788)) ([e906745](https://github.com/supabase/supabase-csharp/commit/e906745f76f25e399514e47f445b555d27dc2db2))
* **auth:** register an OAuth client as an admin ([#786](https://github.com/supabase/supabase-csharp/issues/786)) ([6886804](https://github.com/supabase/supabase-csharp/commit/68868048eb44d3f69c78a3d966199fb359430926))
* **auth:** update an OAuth client as an admin ([#792](https://github.com/supabase/supabase-csharp/issues/792)) ([8fdcc0a](https://github.com/supabase/supabase-csharp/commit/8fdcc0a313af0f5d8d602c92b43281722ee83d38))
* **postgrest:** bulk insert and upsert rows that carry different fields ([#770](https://github.com/supabase/supabase-csharp/issues/770)) ([067dbec](https://github.com/supabase/supabase-csharp/commit/067dbec7057cf7daa76de80d63c88fd7fb39f2f0))
* **postgrest:** cap how many rows an update or delete may affect with MaxAffected ([#771](https://github.com/supabase/supabase-csharp/issues/771)) ([774a112](https://github.com/supabase/supabase-csharp/commit/774a1122808a372d8d54b791626bd7cc6bd1363c))
* **postgrest:** read exactly one row with SingleOrThrowAsync ([#776](https://github.com/supabase/supabase-csharp/issues/776)) ([04db9b8](https://github.com/supabase/supabase-csharp/commit/04db9b8382ffc6443fed6e69e9fbc1e0287d7333))
* **postgrest:** use column defaults for fields omitted from bulk insert or upsert rows ([#774](https://github.com/supabase/supabase-csharp/issues/774)) ([0570438](https://github.com/supabase/supabase-csharp/commit/0570438b717cf19f907c1abf3f24fe1a1245eb81))
* **realtime:** add presence join and leave handlers with the key and presences ([#756](https://github.com/supabase/supabase-csharp/issues/756)) ([9537a08](https://github.com/supabase/supabase-csharp/commit/9537a08247cb1177076f1bee3252742506932e96))
* **realtime:** connect on subscribe when the client has no socket ([#780](https://github.com/supabase/supabase-csharp/issues/780)) ([f8037d3](https://github.com/supabase/supabase-csharp/commit/f8037d37ac42bccda5009e86caa3ce3e6f1a4d09))
* **realtime:** log channel state changes to the supplied logger ([#797](https://github.com/supabase/supabase-csharp/issues/797)) ([e8f3c2b](https://github.com/supabase/supabase-csharp/commit/e8f3c2b1339496358b9a77306c0f22045b58d19e))
* **realtime:** reconnect when the network comes back ([#799](https://github.com/supabase/supabase-csharp/issues/799)) ([fdef791](https://github.com/supabase/supabase-csharp/commit/fdef7916e1ba8f8985ddc01bf09cb68730696881))
* **supabase:** log request outcomes, retries and background work to a supplied logger ([#766](https://github.com/supabase/supabase-csharp/issues/766)) ([7cef7f5](https://github.com/supabase/supabase-csharp/commit/7cef7f5456a3fb3ed50ee349b46917164c2930f4))
* **supabase:** send Storage requests, uploads and downloads through the client supplied in SupabaseOptions.HttpClient ([#758](https://github.com/supabase/supabase-csharp/issues/758)) ([687b978](https://github.com/supabase/supabase-csharp/commit/687b978d2f376218b1f3bbc524b8cbdd501048a1))
* **supabase:** send the current trace context with every request, with an opt-out ([#762](https://github.com/supabase/supabase-csharp/issues/762)) ([fab89ee](https://github.com/supabase/supabase-csharp/commit/fab89ee66e2c1f5ff0c3022e1fff4e05610d4970))


### Bug Fixes

* **realtime:** close a channel removed while it is still joining ([#754](https://github.com/supabase/supabase-csharp/issues/754)) ([cef965d](https://github.com/supabase/supabase-csharp/commit/cef965d90b2510fb6e2462dbf6ec82efbb97679c))
* **realtime:** complete a push only on its own reply ([#781](https://github.com/supabase/supabase-csharp/issues/781)) ([9f398e1](https://github.com/supabase/supabase-csharp/commit/9f398e15395aaa15d7143b364929022c3f8859ef))
* **realtime:** do not open the socket when Disconnect is called during the token lookup ([#782](https://github.com/supabase/supabase-csharp/issues/782)) ([d7a9376](https://github.com/supabase/supabase-csharp/commit/d7a9376bcf1ec69748e0d818732f91b39339934e))
* **realtime:** ignore exceptions thrown by debug handlers ([#731](https://github.com/supabase/supabase-csharp/issues/731)) ([c250f4b](https://github.com/supabase/supabase-csharp/commit/c250f4b109a407c9fc6cd658dbab4283c87a31f1))
* **realtime:** keep presence on a track that replaces phx_ref ([#680](https://github.com/supabase/supabase-csharp/issues/680)) ([55877f2](https://github.com/supabase/supabase-csharp/commit/55877f27ae3c4f71e3c0505c8378512ef10552c1))
* **realtime:** send queued messages after a rejoin ([#755](https://github.com/supabase/supabase-csharp/issues/755)) ([1b5554d](https://github.com/supabase/supabase-csharp/commit/1b5554dbbdecc60b87c185349403c265350bba8d))
* **realtime:** wait ReconnectAfterInterval between reconnect attempts ([#783](https://github.com/supabase/supabase-csharp/issues/783)) ([12b5160](https://github.com/supabase/supabase-csharp/commit/12b5160bdbc1def8862b6e65d504f4a414bf8c85))
* **storage:** add Bucket.FileSizeLimitInBytes to read numeric file_size_limit ([#801](https://github.com/supabase/supabase-csharp/issues/801)) ([58c7832](https://github.com/supabase/supabase-csharp/commit/58c7832b2131f109c6c91367930bd2e431002e9c))
* **storage:** read FileObjectV2.Size as long so objects over 2 GiB deserialize ([#804](https://github.com/supabase/supabase-csharp/issues/804)) ([39b1136](https://github.com/supabase/supabase-csharp/commit/39b1136054a148f4d3a53da861d33136145f3219))

## [8.12.0](https://github.com/supabase/supabase-csharp/compare/v8.11.0...v8.12.0) (2026-11-16)


### Features

* **auth:** change a single sign-on identity provider as an admin ([#728](https://github.com/supabase/supabase-csharp/issues/728)) ([0b8e81b](https://github.com/supabase/supabase-csharp/commit/0b8e81b50aeed83625d04de6ebd64988e6ee2ee6))
* **auth:** choose the OAuth flow type once when the client is created ([#737](https://github.com/supabase/supabase-csharp/issues/737)) ([e12780d](https://github.com/supabase/supabase-csharp/commit/e12780d61519b65b70dcdfd901bb4b94c32632b5))
* **auth:** claim concurrent PKCE flows through caller-owned verifiers ([#710](https://github.com/supabase/supabase-csharp/issues/710)) ([e90ed57](https://github.com/supabase/supabase-csharp/commit/e90ed57f16fcbd339dbbfb474de161ab87475c05))
* **auth:** delete a single sign-on identity provider as an admin ([#721](https://github.com/supabase/supabase-csharp/issues/721)) ([b41c171](https://github.com/supabase/supabase-csharp/commit/b41c171eeb21ca638bc2785b90f3a1e71ac6c0c7))
* **auth:** fetch a single sign-on identity provider as an admin ([#719](https://github.com/supabase/supabase-csharp/issues/719)) ([d90b5be](https://github.com/supabase/supabase-csharp/commit/d90b5be45df9672f834e37ff4bace704c1fb1750))
* **auth:** list single sign-on identity providers as an admin, optionally by resource ID or prefix ([#722](https://github.com/supabase/supabase-csharp/issues/722)) ([846db86](https://github.com/supabase/supabase-csharp/commit/846db86ed6d4044e1c35e3c0fbc4d62ea963ce35))
* **auth:** register a single sign-on identity provider as an admin ([#724](https://github.com/supabase/supabase-csharp/issues/724)) ([328b37c](https://github.com/supabase/supabase-csharp/commit/328b37c43e6887a6121776da3c21cb73ea2859d6))
* **auth:** sign in with a Solana or Ethereum wallet signature ([#707](https://github.com/supabase/supabase-csharp/issues/707)) ([231265d](https://github.com/supabase/supabase-csharp/commit/231265d69fdbe8428449b1746cd872caad47d628))
* **auth:** sign up with PKCE and a messaging channel, returning a SignUpState ([#713](https://github.com/supabase/supabase-csharp/issues/713)) ([1176478](https://github.com/supabase/supabase-csharp/commit/1176478253c23f793ec84fa0311ad779cbe08eb3))
* **auth:** tell listeners why the user was signed out ([#708](https://github.com/supabase/supabase-csharp/issues/708)) ([79cb53e](https://github.com/supabase/supabase-csharp/commit/79cb53e6d95260b489352c4b0b3dae1bd1a59ae9))
* **postgrest,storage,functions:** supply the access token from an async callback on every request ([#735](https://github.com/supabase/supabase-csharp/issues/735)) ([a627781](https://github.com/supabase/supabase-csharp/commit/a6277815868aa8a70ff60c7812d5a482bd8308ec))
* **realtime:** join a private channel with the client's own access token ([#745](https://github.com/supabase/supabase-csharp/issues/745)) ([bc7e954](https://github.com/supabase/supabase-csharp/commit/bc7e954a7510d3d05cec2e081f69a56602bc297e))
* **realtime:** probe the connection when the app returns to the foreground ([#732](https://github.com/supabase/supabase-csharp/issues/732)) ([cba62c7](https://github.com/supabase/supabase-csharp/commit/cba62c72823a19237e0bbd1d534a82e178c3db67))
* **supabase:** authenticate the client through a third-party auth provider ([#741](https://github.com/supabase/supabase-csharp/issues/741)) ([3653d66](https://github.com/supabase/supabase-csharp/commit/3653d66d4cb3a7b7ecfae82954197f564a31842e))
* **supabase:** declare OAuth redirect detection not applicable to the .NET SDK ([#734](https://github.com/supabase/supabase-csharp/issues/734)) ([7cc1156](https://github.com/supabase/supabase-csharp/commit/7cc115619954f683f45b745cb7ca0f1691a1b836))


### Bug Fixes

* **auth:** keep the local session when a global sign-out fails on the server ([#714](https://github.com/supabase/supabase-csharp/issues/714)) ([d9c4814](https://github.com/supabase/supabase-csharp/commit/d9c4814033c77f5a64b9c50014e3ea791f0ad82c))
* **auth:** resume ExchangeCodeForSession off the caller's synchronization context ([#705](https://github.com/supabase/supabase-csharp/issues/705)) ([c707a22](https://github.com/supabase/supabase-csharp/commit/c707a220e335e21ce95a7419303fc5dfdb38087b))
* **auth:** return the PKCE verifier from an SSO sign-in ([#709](https://github.com/supabase/supabase-csharp/issues/709)) ([c341327](https://github.com/supabase/supabase-csharp/commit/c341327848ea2f1fb6941d26551ff9e58d7e0800))
* **auth:** show which provider an SsoProviderReference addresses in ToString ([#730](https://github.com/supabase/supabase-csharp/issues/730)) ([0bda9b4](https://github.com/supabase/supabase-csharp/commit/0bda9b48515941adb9ec537725cc8b0b0fd24046))
* **realtime:** clear only the given presence event type ([#733](https://github.com/supabase/supabase-csharp/issues/733)) ([9f33f57](https://github.com/supabase/supabase-csharp/commit/9f33f57b43cce86f20d5aafb29918f8dacdf7d2c))
* **realtime:** stop sending phx_ref in the presence track payload ([#699](https://github.com/supabase/supabase-csharp/issues/699)) ([1110a71](https://github.com/supabase/supabase-csharp/commit/1110a71ce99f9fa24c4e99c6d36b9dd6079df0f1))
* **supabase:** pass the MFA-verified access token to Realtime instead of throwing ([#704](https://github.com/supabase/supabase-csharp/issues/704)) ([5142a49](https://github.com/supabase/supabase-csharp/commit/5142a49c06919c9005015d713f5262d3d18f9048))

## [8.11.0](https://github.com/supabase/supabase-csharp/compare/v8.10.0...v8.11.0) (2026-11-11)


### Features

* **gotrue:** send the PKCE code challenge on resend ([#685](https://github.com/supabase/supabase-csharp/issues/685)) ([bddbc62](https://github.com/supabase/supabase-csharp/commit/bddbc62534b169c9982104bc156951cfba2f60be))
* **realtime:** add a connection state getter to the client ([#695](https://github.com/supabase/supabase-csharp/issues/695)) ([725745f](https://github.com/supabase/supabase-csharp/commit/725745ff219e87f64be2655353ef5b55e5954099))
* **realtime:** add an access token callback ([#697](https://github.com/supabase/supabase-csharp/issues/697)) ([001655c](https://github.com/supabase/supabase-csharp/commit/001655c56e9b3488685a090b9b5e10c299f874e2))
* **realtime:** broadcast over HTTP without subscribing ([#623](https://github.com/supabase/supabase-csharp/issues/623)) ([60e27ff](https://github.com/supabase/supabase-csharp/commit/60e27ff12ba026d12d1879227c0a37cd4751a088))
* **realtime:** claim get_channels through Subscriptions ([#694](https://github.com/supabase/supabase-csharp/issues/694)) ([f84cae7](https://github.com/supabase/supabase-csharp/commit/f84cae777ab3fa3ee5e5c6ee09aa7fcde1f54b02))
* **realtime:** claim presence_state ([#698](https://github.com/supabase/supabase-csharp/issues/698)) ([41966ea](https://github.com/supabase/supabase-csharp/commit/41966ea802b39d677add64b55d0445fb48e5bb33))


### Bug Fixes

* **realtime:** keep receiving when a frame cannot be decoded ([#683](https://github.com/supabase/supabase-csharp/issues/683)) ([6abb83c](https://github.com/supabase/supabase-csharp/commit/6abb83c8d5f344cfb2a524a6fc774fcc635ce3fc))

## [8.10.0](https://github.com/supabase/supabase-csharp/compare/v8.9.0...v8.10.0) (2026-11-09)


### Features

* **realtime:** add heartbeat handlers ([#684](https://github.com/supabase/supabase-csharp/issues/684)) ([4acb7ae](https://github.com/supabase/supabase-csharp/commit/4acb7ae596c2d69444c39555fec9e507c1c209ea))


### Bug Fixes

* **realtime:** close channels on disconnect ([#670](https://github.com/supabase/supabase-csharp/issues/670)) ([1adfe3a](https://github.com/supabase/supabase-csharp/commit/1adfe3af02156ce02cd777cddfe23f9dba9d3558))
* **realtime:** close the socket when Disconnect runs before a connect finishes ([#681](https://github.com/supabase/supabase-csharp/issues/681)) ([9fa61fb](https://github.com/supabase/supabase-csharp/commit/9fa61fb04222d3dd05a702c8b381bde3462a156c))
* **realtime:** fail Subscribe when the channel closes during the join ([#671](https://github.com/supabase/supabase-csharp/issues/671)) ([9209e0b](https://github.com/supabase/supabase-csharp/commit/9209e0b81b04c541a8166f449bcae5c4d3980ab3))
* **realtime:** keep receiving when a message handler throws ([#677](https://github.com/supabase/supabase-csharp/issues/677)) ([72af5ca](https://github.com/supabase/supabase-csharp/commit/72af5cafcecd390045262a138f677dd8757cfa75))
* **realtime:** keep the socket going when a state or error handler throws ([#682](https://github.com/supabase/supabase-csharp/issues/682)) ([d2eb06b](https://github.com/supabase/supabase-csharp/commit/d2eb06bc40072f72dcf919a871c7198fa24e9502))
* **realtime:** report Close when the connection drops ([#674](https://github.com/supabase/supabase-csharp/issues/674)) ([2910494](https://github.com/supabase/supabase-csharp/commit/2910494bff3ea440cf622acfaa57252ee608207e))

## [8.9.0](https://github.com/supabase/supabase-csharp/compare/v8.8.0...v8.9.0) (2026-11-04)


### Features

* **auth:** delete a user's passkey as an admin ([#653](https://github.com/supabase/supabase-csharp/issues/653)) ([55f5b46](https://github.com/supabase/supabase-csharp/commit/55f5b46e2860be91e16b96b5e2a7ff59e147715e))
* **auth:** delete one of the signed-in user's passkeys ([#637](https://github.com/supabase/supabase-csharp/issues/637)) ([a279fa8](https://github.com/supabase/supabase-csharp/commit/a279fa83c08b37b8c99813cc3ce67d6811eca45b))
* **auth:** list a user's passkeys as an admin ([#651](https://github.com/supabase/supabase-csharp/issues/651)) ([c9f335f](https://github.com/supabase/supabase-csharp/commit/c9f335fa24745d76f40a02b3ee5e8fe74067a3a2))
* **auth:** list the signed-in user's passkeys ([#634](https://github.com/supabase/supabase-csharp/issues/634)) ([5dc5845](https://github.com/supabase/supabase-csharp/commit/5dc584548710efd8121ecb8f6362f1882ef4da5a))
* **auth:** regenerate a user's MFA recovery codes ([#643](https://github.com/supabase/supabase-csharp/issues/643)) ([ebeb52f](https://github.com/supabase/supabase-csharp/commit/ebeb52ff0b56f991facd8245d30a7ca179d28380))
* **auth:** register a passkey for the signed-in user ([#649](https://github.com/supabase/supabase-csharp/issues/649)) ([a3dd4e6](https://github.com/supabase/supabase-csharp/commit/a3dd4e6ccd84de472f3b48957a8182ecedc43e4b))
* **auth:** rename one of the signed-in user's passkeys ([#645](https://github.com/supabase/supabase-csharp/issues/645)) ([de1b9df](https://github.com/supabase/supabase-csharp/commit/de1b9dfda6e2fbbb3295cdaeecc87ded2f512f98))
* **auth:** sign in with a passkey ([#646](https://github.com/supabase/supabase-csharp/issues/646)) ([db8636d](https://github.com/supabase/supabase-csharp/commit/db8636d714720063f14fa0e146f73e71dd98d80a))
* **realtime:** remove all channels in one call ([#633](https://github.com/supabase/supabase-csharp/issues/633)) ([8bf642e](https://github.com/supabase/supabase-csharp/commit/8bf642e351c2aee5ff062d8147efa62d3fbf2e76))


### Bug Fixes

* **realtime:** drop presences that left during a reconnect ([#661](https://github.com/supabase/supabase-csharp/issues/661)) ([1c7917f](https://github.com/supabase/supabase-csharp/commit/1c7917fe601ac23b85a4c9f38d356ff3ec1d3ce5))
* **realtime:** guard socket handler lists against concurrent changes ([#662](https://github.com/supabase/supabase-csharp/issues/662)) ([1e3891b](https://github.com/supabase/supabase-csharp/commit/1e3891b93a2dc7a1b5dd8bd42e642d80335b80c8))
* **realtime:** tell state handlers when the socket reconnects ([#660](https://github.com/supabase/supabase-csharp/issues/660)) ([b3dbbb2](https://github.com/supabase/supabase-csharp/commit/b3dbbb2012d39eff45212f3db5ea257a73931fd6))

## [8.8.0](https://github.com/supabase/supabase-csharp/compare/v8.7.0...v8.8.0) (2026-11-02)


### Features

* **auth:** generate the signed-in user's MFA recovery codes ([#626](https://github.com/supabase/supabase-csharp/issues/626)) ([0772b24](https://github.com/supabase/supabase-csharp/commit/0772b24d9c4cfd2931b94fbf0e0385cccce9a945))
* **auth:** verify an MFA recovery code to reach aal2 ([#627](https://github.com/supabase/supabase-csharp/issues/627)) ([d01c630](https://github.com/supabase/supabase-csharp/commit/d01c6308fbdac56fff423ea14967e18f5aad5ef6))


### Bug Fixes

* **realtime:** keep presence when one of several connections leaves ([#620](https://github.com/supabase/supabase-csharp/issues/620)) ([5002b2e](https://github.com/supabase/supabase-csharp/commit/5002b2e53257fe9908d980eca0cb7d17278c6133))
* **supabase:** don't propagate the Authorization header on the Realtime client ([#622](https://github.com/supabase/supabase-csharp/issues/622)) ([f9bf4a3](https://github.com/supabase/supabase-csharp/commit/f9bf4a321fca0d64f0daf5c24a8c1f35ef9f5710))

## [8.7.0](https://github.com/supabase/supabase-csharp/compare/v8.6.0...v8.7.0) (2026-10-30)


### Features

* **auth:** fetch a custom OAuth/OIDC provider as an admin ([#591](https://github.com/supabase/supabase-csharp/issues/591)) ([f5cd18a](https://github.com/supabase/supabase-csharp/commit/f5cd18a205f5d9a20076db364989ff495f8b7f84))
* **auth:** list custom OAuth/OIDC providers as an admin ([#599](https://github.com/supabase/supabase-csharp/issues/599)) ([2a9534d](https://github.com/supabase/supabase-csharp/commit/2a9534db3a8d3c5d0a77627ac460c40aa848ab46))
* **auth:** list the identities linked to the signed-in user ([#606](https://github.com/supabase/supabase-csharp/issues/606)) ([eba25d5](https://github.com/supabase/supabase-csharp/commit/eba25d56e6989f540c3a360064995bdd596c6986))
* **auth:** read how many MFA recovery codes the signed-in user has left ([#610](https://github.com/supabase/supabase-csharp/issues/610)) ([ab86bc3](https://github.com/supabase/supabase-csharp/commit/ab86bc379d5c54892459d07d50636d1fdadbb8f2))
* **auth:** register a custom OAuth/OIDC provider as an admin ([#590](https://github.com/supabase/supabase-csharp/issues/590)) ([4c11610](https://github.com/supabase/supabase-csharp/commit/4c116105e321b2d54099c5fcceca2f3b99f70f8e))
* **auth:** remove the signed-in user's MFA recovery codes ([#611](https://github.com/supabase/supabase-csharp/issues/611)) ([d4ea5eb](https://github.com/supabase/supabase-csharp/commit/d4ea5ebb8a689d191148c268203936cf84084728))
* **auth:** sign a user out from their access token as an admin ([#594](https://github.com/supabase/supabase-csharp/issues/594)) ([540e40f](https://github.com/supabase/supabase-csharp/commit/540e40f85f61a9db1ca9e671085c3591a3879ff3))
* **auth:** update a custom OAuth/OIDC provider as an admin ([#600](https://github.com/supabase/supabase-csharp/issues/600)) ([16a3d2a](https://github.com/supabase/supabase-csharp/commit/16a3d2a2d57ba0105452cb1d7084b4016d7c6e07))
* **auth:** update a user's MFA factor as an admin ([#609](https://github.com/supabase/supabase-csharp/issues/609)) ([37bfcf9](https://github.com/supabase/supabase-csharp/commit/37bfcf9c5d241eb2b1ecb4746182cca5eef37141))


### Bug Fixes

* **quality-gate:** stop baselines from loosening ([#615](https://github.com/supabase/supabase-csharp/issues/615)) ([d333a89](https://github.com/supabase/supabase-csharp/commit/d333a8928f23dfc5ecedcc2b2ef47c780d0c4e70))

## [8.6.0](https://github.com/supabase/supabase-csharp/compare/v8.5.1...v8.6.0) (2026-10-29)


### Features

* **auth:** delete a custom OAuth/OIDC provider as an admin ([#581](https://github.com/supabase/supabase-csharp/issues/581)) ([37f7322](https://github.com/supabase/supabase-csharp/commit/37f7322849447c3bc4472c6f1cd5a883ba7f8081))


### Bug Fixes

* **auth:** keep caller-supplied ids inside one request path segment ([#586](https://github.com/supabase/supabase-csharp/issues/586)) ([7c6d452](https://github.com/supabase/supabase-csharp/commit/7c6d452911fdc4c8f72d22d0e2bd82ce11bd1163))
* **auth:** URL-encode redirect_to on otp, recover, invite, generate_link and resend ([#552](https://github.com/supabase/supabase-csharp/issues/552)) ([b6fb44b](https://github.com/supabase/supabase-csharp/commit/b6fb44b557b255a8ed81e02ae4aa0c7acfe287cc))
* **core:** report Unity version, platform and runtime in X-Client-Info ([#556](https://github.com/supabase/supabase-csharp/issues/556)) ([e1ede3f](https://github.com/supabase/supabase-csharp/commit/e1ede3f752c4194a21a637f12f1453ec8f9aafa4))

## [8.5.1](https://github.com/supabase/supabase-csharp/compare/v8.5.0...v8.5.1) (2026-10-26)


### Bug Fixes

* **core:** cache X-Client-Info header per client assembly ([#548](https://github.com/supabase/supabase-csharp/issues/548)) ([731e1f8](https://github.com/supabase/supabase-csharp/commit/731e1f827d0b525b5af7a153b37685021002037a))
* **realtime:** reconnect when a heartbeat goes unanswered ([#547](https://github.com/supabase/supabase-csharp/issues/547)) ([7ee329b](https://github.com/supabase/supabase-csharp/commit/7ee329b01dff4871e960bc80b580d6a3bb3ecf03))

## [8.5.0](https://github.com/supabase/supabase-csharp/compare/v8.4.0...v8.5.0) (2026-10-23)


### Features

* **capability-matrix:** add attributes to flag capabilities on public members ([#520](https://github.com/supabase/supabase-csharp/issues/520)) ([72413f6](https://github.com/supabase/supabase-csharp/commit/72413f6496307c364d4e8fb43944a604025a20cb))
* **gotrue:** add resend api to request confirmation code ([#435](https://github.com/supabase/supabase-csharp/issues/435)) ([10295e1](https://github.com/supabase/supabase-csharp/commit/10295e11481a5f28e0468aca685a6ce881b60378))
* **realtime:** optionally disconnect when the last channel closes ([#540](https://github.com/supabase/supabase-csharp/issues/540)) ([03eead9](https://github.com/supabase/supabase-csharp/commit/03eead990cb894f234d8a52e9da70d844efb03eb))


### Bug Fixes

* **functions:** stop writing request headers into the caller's options ([#521](https://github.com/supabase/supabase-csharp/issues/521)) ([f02ac89](https://github.com/supabase/supabase-csharp/commit/f02ac89dbe0486c349376aa63a95c0083342b3da))
* **postgrest:** stop a failed cached Get from crashing the app ([#525](https://github.com/supabase/supabase-csharp/issues/525)) ([8cfbc2b](https://github.com/supabase/supabase-csharp/commit/8cfbc2b505dcd9c496b01f4ed10e0f4f744c6a43))
* **postgrest:** stop setting Upsert on the caller's options ([#522](https://github.com/supabase/supabase-csharp/issues/522)) ([a6299f1](https://github.com/supabase/supabase-csharp/commit/a6299f16fd52d62f5c00b7a101d2a974f2be1207))
* **realtime:** fire every matching postgres changes handler ([#539](https://github.com/supabase/supabase-csharp/issues/539)) ([0b4baca](https://github.com/supabase/supabase-csharp/commit/0b4baca01b3b020757a4210945ff5e5a3a7e6db3))
* **realtime:** forget a channel on Unsubscribe ([#527](https://github.com/supabase/supabase-csharp/issues/527)) ([3c870ba](https://github.com/supabase/supabase-csharp/commit/3c870ba9fc39e03f8c859abc8a1240c9045b0a6e))
* **realtime:** keep the socket when ConnectAsync is called again ([#541](https://github.com/supabase/supabase-csharp/issues/541)) ([58e0010](https://github.com/supabase/supabase-csharp/commit/58e0010036246f9ead7a3cad86a26bd97d01487b))
* **realtime:** send the join ref with every channel push ([#526](https://github.com/supabase/supabase-csharp/issues/526)) ([f6ae616](https://github.com/supabase/supabase-csharp/commit/f6ae616c288421adedbb7fb5477f82d5f5a5ea80))
* **realtime:** stop timed out pushes from leaking ([#543](https://github.com/supabase/supabase-csharp/issues/543)) ([bca182f](https://github.com/supabase/supabase-csharp/commit/bca182fbedc305b0ff80bdd098a81a02bb4fbb64))
* **supabase:** reset the Realtime token to the API key on sign-out ([#532](https://github.com/supabase/supabase-csharp/issues/532)) ([29333a3](https://github.com/supabase/supabase-csharp/commit/29333a391a57726958becc7d7d7ac3814761f133))

## [8.4.0](https://github.com/supabase/supabase-csharp/compare/v8.3.1...v8.4.0) (2026-10-16)


### Features

* **functions:** add SetAuth ([#510](https://github.com/supabase/supabase-csharp/issues/510)) ([32ab403](https://github.com/supabase/supabase-csharp/commit/32ab403ce9ac318283499496f1a776e3f5a6f7b0))
* **gotrue:** add StartAutoRefresh and StopAutoRefresh ([#505](https://github.com/supabase/supabase-csharp/issues/505)) ([3ff0b95](https://github.com/supabase/supabase-csharp/commit/3ff0b95bcfc8bd4fef116991fab643c4551bf187))
* **postgrest:** add a request timeout ([#512](https://github.com/supabase/supabase-csharp/issues/512)) ([ed0f93c](https://github.com/supabase/supabase-csharp/commit/ed0f93ca93e42053ba5c6685d7ef8f191f2d5df7))
* **postgrest:** add StripNulls ([#509](https://github.com/supabase/supabase-csharp/issues/509)) ([b89c83e](https://github.com/supabase/supabase-csharp/commit/b89c83eba7f8eb98652252bc0c2db1f104f21628))
* **postgrest:** report a 414 as UriTooLong ([#513](https://github.com/supabase/supabase-csharp/issues/513)) ([800777d](https://github.com/supabase/supabase-csharp/commit/800777d6e88b8a84d688cf214da743a412709150))
* **storage:** add ListV2Async for paged listing ([#504](https://github.com/supabase/supabase-csharp/issues/504)) ([a83801b](https://github.com/supabase/supabase-csharp/commit/a83801bc1265e68ceb5b2c99680a169da5e8e94a))


### Bug Fixes

* **dependency-injection:** avoid setting proxy when it's null ([#503](https://github.com/supabase/supabase-csharp/issues/503)) ([611c6eb](https://github.com/supabase/supabase-csharp/commit/611c6ebae1788e1a382c606ede243ac75ad341f7))
* **storage:** throw SupabaseStorageException when TusException has no response ([#508](https://github.com/supabase/supabase-csharp/issues/508)) ([ac9c67a](https://github.com/supabase/supabase-csharp/commit/ac9c67ace7f9609e1df93aba29b0a517e697fe94))

## [8.3.1](https://github.com/supabase/supabase-csharp/compare/v8.3.0...v8.3.1) (2026-10-09)


### Bug Fixes

* **gotrue:** classify auth errors by error_code ([#431](https://github.com/supabase/supabase-csharp/issues/431)) ([4d61db6](https://github.com/supabase/supabase-csharp/commit/4d61db6d22a1f7d42356b1c0dea6aa58f8b190b2))
* **gotrue:** reuse the HttpClient when a proxy is set ([#478](https://github.com/supabase/supabase-csharp/issues/478)) ([9993ea0](https://github.com/supabase/supabase-csharp/commit/9993ea0a236300952566b7611506924d4751c42a))
* **gotrue:** throw a GotrueException for a non-JSON 2xx body ([#494](https://github.com/supabase/supabase-csharp/issues/494)) ([19ad898](https://github.com/supabase/supabase-csharp/commit/19ad89810641f1800c8ccae63d7b7e53daae5e5c))
* **gotrue:** verify ES256 tokens on the server when the platform has no ECDsa ([#482](https://github.com/supabase/supabase-csharp/issues/482)) ([9b68791](https://github.com/supabase/supabase-csharp/commit/9b687918b31002fb7e8fd5632c0c1c9b400f3102))
* **postgrest:** reuse the HttpClient when a proxy is set ([#477](https://github.com/supabase/supabase-csharp/issues/477)) ([8552e15](https://github.com/supabase/supabase-csharp/commit/8552e15e4faf1ca760f38a701716476f3093045a))
* **realtime:** fail subscribe when the join times out ([#480](https://github.com/supabase/supabase-csharp/issues/480)) ([9b80ab2](https://github.com/supabase/supabase-csharp/commit/9b80ab27532474943843de153be37a0aea799171))
* **realtime:** stop deserializing `postgres_change` into the typed payload ([#491](https://github.com/supabase/supabase-csharp/issues/491)) ([718313d](https://github.com/supabase/supabase-csharp/commit/718313d838fc8492ba1ebad39a742d807af5bf05))
* **storage:** finish an empty resumable upload at the create ([#500](https://github.com/supabase/supabase-csharp/issues/500)) ([b68300d](https://github.com/supabase/supabase-csharp/commit/b68300d8e69e5c94dac5e1a4e641a98ab579b657))
* **storage:** reuse the client's HttpClients in From ([#476](https://github.com/supabase/supabase-csharp/issues/476)) ([d122da0](https://github.com/supabase/supabase-csharp/commit/d122da080d2c19f044738bfb1ff76920be220734))
* **storage:** throw a SupabaseStorageException for a non-JSON 2xx body ([#495](https://github.com/supabase/supabase-csharp/issues/495)) ([9ead331](https://github.com/supabase/supabase-csharp/commit/9ead331cc193e98ae96d9decfe61aee961fb27d0))
* **storage:** throw when a resumable upload chunk is cancelled or fails ([#475](https://github.com/supabase/supabase-csharp/issues/475)) ([b298f95](https://github.com/supabase/supabase-csharp/commit/b298f95a22522ebbb922c3c51265bea7951e6880))

## [8.3.0](https://github.com/supabase/supabase-csharp/compare/v8.2.0...v8.3.0) (2026-10-05)


### Features

* **gotrue:** add a captcha token to password sign-in ([#457](https://github.com/supabase/supabase-csharp/issues/457)) ([58ab7a4](https://github.com/supabase/supabase-csharp/commit/58ab7a4b92b15a404727ec7e306974eb6f26d3b8))
* **gotrue:** add a captcha token to sign-up options ([#453](https://github.com/supabase/supabase-csharp/issues/453)) ([86be817](https://github.com/supabase/supabase-csharp/commit/86be81740c2e8d5992380d6af7e38d8a319868e4))
* **gotrue:** add sign-out scope to the stateless client ([#447](https://github.com/supabase/supabase-csharp/issues/447)) ([437f5a5](https://github.com/supabase/supabase-csharp/commit/437f5a560ba3942d17b294667d127f51b374088a))


### Bug Fixes

* **core:** avoid setting proxy when it's null  ([#485](https://github.com/supabase/supabase-csharp/issues/485)) ([b6f942a](https://github.com/supabase/supabase-csharp/commit/b6f942a887c69323e1d56c5f4e67062e600bc4ae))
* **functions:** return null from `Invoke<T>` for an empty body ([#462](https://github.com/supabase/supabase-csharp/issues/462)) ([ae23b98](https://github.com/supabase/supabase-csharp/commit/ae23b9837f9a15e718b80b26ef0e4f7cde01bd40))
* **functions:** send the caller's content-type instead of dropping it ([#451](https://github.com/supabase/supabase-csharp/issues/451)) ([6690b0d](https://github.com/supabase/supabase-csharp/commit/6690b0d29aa83b9571aae41459f59ed71b32ed26))
* **gotrue:** sign out locally even if the server call fails ([#448](https://github.com/supabase/supabase-csharp/issues/448)) ([b7a046b](https://github.com/supabase/supabase-csharp/commit/b7a046ba27d54b89e5451cbfd3142eea81ba78bd))
* **postgrest:** throw a PostgrestException for a non-JSON 2xx body ([#459](https://github.com/supabase/supabase-csharp/issues/459)) ([5a815e6](https://github.com/supabase/supabase-csharp/commit/5a815e67724f3c4ad88e133513e2130ef70b7055))
* **realtime:** skip unreadable json arrays instead of failing the record ([#449](https://github.com/supabase/supabase-csharp/issues/449)) ([16c0ab6](https://github.com/supabase/supabase-csharp/commit/16c0ab69bfbf9a66cc083db903c6047b922c5fcb))
* **storage:** close the local file after a resumable upload ([#466](https://github.com/supabase/supabase-csharp/issues/466)) ([510c23c](https://github.com/supabase/supabase-csharp/commit/510c23c9e002704c1de911b40884852f69799362))
* **storage:** use fresh headers on upload ([#468](https://github.com/supabase/supabase-csharp/issues/468)) ([7c72c13](https://github.com/supabase/supabase-csharp/commit/7c72c1357e05e75459c49e61d6b54c8fd69665f5))
* **storage:** use per-request headers on uploads ([#470](https://github.com/supabase/supabase-csharp/issues/470)) ([aa15b97](https://github.com/supabase/supabase-csharp/commit/aa15b97766ea1a43b017db04dd5fdf2f6598349a))

## [8.2.0](https://github.com/supabase/supabase-csharp/compare/v8.1.1...v8.2.0) (2026-09-24)


### Features

* **gotrue:** add GetClaimsAsync with local JWKS verification ([#439](https://github.com/supabase/supabase-csharp/issues/439)) ([ad1513c](https://github.com/supabase/supabase-csharp/commit/ad1513cf04d7b2aa42d6e0ce7afbb06bf6e7122e))


### Bug Fixes

* **postgrest:** allow null reference values in Set ([#434](https://github.com/supabase/supabase-csharp/issues/434)) ([e1bfe19](https://github.com/supabase/supabase-csharp/commit/e1bfe19b5a12b1679a2693667ec47262bb38dd9e))
* **postgrest:** resolve nullable Value in bare boolean predicates ([#432](https://github.com/supabase/supabase-csharp/issues/432)) ([9e6cc43](https://github.com/supabase/supabase-csharp/commit/9e6cc43293a0c2044fa94bad65c21dbdc50be567))
* **realtime:** parse postgres array literals instead of splitting on commas ([#436](https://github.com/supabase/supabase-csharp/issues/436)) ([5bdf30e](https://github.com/supabase/supabase-csharp/commit/5bdf30ef34773ee29ee570aebf365a0303481de5))
* **release:** replace automatic changes on master with PRs, fix repository owner after organization change ([#433](https://github.com/supabase/supabase-csharp/issues/433)) ([296b165](https://github.com/supabase/supabase-csharp/commit/296b165392cdaaa97159d918c96d97f7c954d531))

## [8.1.1](https://github.com/supabase/supabase-csharp/compare/v8.1.0...v8.1.1) (2026-09-14)


### Bug Fixes

* **gotrue:** keep the user from a sign-up awaiting confirmation ([#426](https://github.com/supabase/supabase-csharp/issues/426)) ([fd6fd5f](https://github.com/supabase/supabase-csharp/commit/fd6fd5f7bd2bc7bfb7846c6a422dc311512c5a70))
* **gotrue:** stop copying the user token into apikey header ([#425](https://github.com/supabase/supabase-csharp/issues/425)) ([854920d](https://github.com/supabase/supabase-csharp/commit/854920de8cd6963b7f78db2939d392585969ad4f))
* **postgrest:** keep the test of a ternary in Where filters ([#422](https://github.com/supabase/supabase-csharp/issues/422)) ([f4fc450](https://github.com/supabase/supabase-csharp/commit/f4fc450feec4b452c84a515fe7ba1b9a47001255))
* **postgrest:** resolve nullable Value comparisons to mapped columns ([#430](https://github.com/supabase/supabase-csharp/issues/430)) ([a3c50b0](https://github.com/supabase/supabase-csharp/commit/a3c50b0f3e97cdbc5da003947f9f7ce095160a10))
* **postgrest:** stop duplicating the package id in X-Client-Info ([#418](https://github.com/supabase/supabase-csharp/issues/418)) ([6c734dc](https://github.com/supabase/supabase-csharp/commit/6c734dcca7b57b4f8dbe5ae81220fe408e3d578d))
* **storage:** forward metadata and custom headers in UploadToSignedUrl ([#423](https://github.com/supabase/supabase-csharp/issues/423)) ([e04bc03](https://github.com/supabase/supabase-csharp/commit/e04bc03e3d586e0d57875bdfc868c6bb8eb20a8a))

## [8.1.0](https://github.com/supabase-community/supabase-csharp/compare/v8.0.0...v8.1.0) (2026-09-07)


### Features

* **functions:** stream edge function responses ([#417](https://github.com/supabase-community/supabase-csharp/issues/417)) ([649d922](https://github.com/supabase-community/supabase-csharp/commit/649d92254ab8405d4b47287bf2d62632b827d2c6))
* **realtime:** add `enabled` flag for opt-in initial presence sync ([#407](https://github.com/supabase-community/supabase-csharp/issues/407)) ([ecb6b11](https://github.com/supabase-community/supabase-csharp/commit/ecb6b11546dc97e1979e71b07fed5e572987d028))


### Bug Fixes

* **postgrest:** keep '!' and unary minus on captured values in Where filters ([#414](https://github.com/supabase-community/supabase-csharp/issues/414)) ([0edc5d9](https://github.com/supabase-community/supabase-csharp/commit/0edc5d96a91e300ad8f22bfe6873f6ccb4317c30))
* **postgrest:** write int arrays as json arrays and reject bad literals with JsonException ([#408](https://github.com/supabase-community/supabase-csharp/issues/408)) ([e479c9e](https://github.com/supabase-community/supabase-csharp/commit/e479c9e65d2be03753da22b75cd8843e08a508ee))

## [8.0.0](https://github.com/supabase-community/supabase-csharp/compare/v7.4.0...v8.0.0) (2026-09-03)


### ⚠ BREAKING CHANGES

* **gotrue:** stop sending OAuth state to /authorize ([#388](https://github.com/supabase-community/supabase-csharp/issues/388))
* **realtime:** throw exception when updating postgres_changes after channel joins ([#385](https://github.com/supabase-community/supabase-csharp/issues/385))
* **postgrest:** throw on multi-row Single() result instead of returning null ([#346](https://github.com/supabase-community/supabase-csharp/issues/346))
* **gotrue:** add retry/backoff and injectable HttpClient support ([#371](https://github.com/supabase-community/supabase-csharp/issues/371))
* **supabase:** migrate from Newtonsoft.Json to System.Text.Json ([#360](https://github.com/supabase-community/supabase-csharp/issues/360))
* **realtime:** migrate from Newtonsoft.Json to System.Text.Json
* **postgrest:** migrate from Newtonsoft.Json to System.Text.Json
* **storage:** migrate from Newtonsoft.Json to System.Text.Json ([#358](https://github.com/supabase-community/supabase-csharp/issues/358))
* **gotrue:** migrate from Newtonsoft.Json to System.Text.Json ([#357](https://github.com/supabase-community/supabase-csharp/issues/357))
* **functions:** migrate from Newtonsoft.Json to System.Text.Json ([#356](https://github.com/supabase-community/supabase-csharp/issues/356))
* packages now target netstandard2.1 instead of netstandard2.0. .NET Framework consumers (netstandard2.0 is its ceiling) and pre-netstandard2.1 runtimes (Mono <6.4, older Xamarin/Unity) can no longer reference these packages and must move to a netstandard2.1-capable target (.NET Core 3.0+/.NET 5+).
* **postgrest:** IPostgrestTable.Delete(QueryOptions?, CancellationToken) and its Table implementation now return Task<ModeledResponse> instead of Task. await table.Delete() is unaffected; code that assigns the result to Task or captures the method group must be recompiled/adjusted.

### Features

* **core:** add retry/backoff plumbing for injectable HttpClient support ([#367](https://github.com/supabase-community/supabase-csharp/issues/367)) ([eda8d8d](https://github.com/supabase-community/supabase-csharp/commit/eda8d8d3458469369b78fe2d5148e0d588acbd6e))
* **dependency-injection:** add Supabase.Extensions.DependencyInjection package ([#387](https://github.com/supabase-community/supabase-csharp/issues/387)) ([a4692ee](https://github.com/supabase-community/supabase-csharp/commit/a4692eecdb1717cbc7279eb9a5500c15e9dc87d2))
* **functions:** add retry/backoff and injectable HttpClient support ([#370](https://github.com/supabase-community/supabase-csharp/issues/370)) ([21e198a](https://github.com/supabase-community/supabase-csharp/commit/21e198afa5f21638e34476322c3867917277e01f))
* **functions:** migrate from Newtonsoft.Json to System.Text.Json ([#356](https://github.com/supabase-community/supabase-csharp/issues/356)) ([3f9780d](https://github.com/supabase-community/supabase-csharp/commit/3f9780dd331626901e297bb3ce1a88399eb86240))
* **gotrue:** add cloudflare errors code ([#398](https://github.com/supabase-community/supabase-csharp/issues/398)) ([a038165](https://github.com/supabase-community/supabase-csharp/commit/a038165076135e4316e9b71624047cd51048d0ea))
* **gotrue:** add retry/backoff and injectable HttpClient support ([#371](https://github.com/supabase-community/supabase-csharp/issues/371)) ([74a72d0](https://github.com/supabase-community/supabase-csharp/commit/74a72d0921373ad9375853ebd53bf3d2fc65c93d))
* **gotrue:** migrate from Newtonsoft.Json to System.Text.Json ([#357](https://github.com/supabase-community/supabase-csharp/issues/357)) ([0d58f45](https://github.com/supabase-community/supabase-csharp/commit/0d58f4581b7e77fd155c4460c698245dd22cb980))
* **gotrue:** support async session persistence ([#399](https://github.com/supabase-community/supabase-csharp/issues/399)) ([e0d494e](https://github.com/supabase-community/supabase-csharp/commit/e0d494e68e085db8e04d23398442eca0cb917d67))
* **gotrue:** support soft-delete on admin DeleteUser ([#402](https://github.com/supabase-community/supabase-csharp/issues/402)) ([ed9e5c4](https://github.com/supabase-community/supabase-csharp/commit/ed9e5c4fd921a78b7cf2dcb3573a87df2401af08))
* **postgrest:** add injectable HttpClient support ([#376](https://github.com/supabase-community/supabase-csharp/issues/376)) ([f6bfa69](https://github.com/supabase-community/supabase-csharp/commit/f6bfa69a19ce72eee2c631d0910aa462fffa0a50))
* **postgrest:** add opt-in retry option ([#375](https://github.com/supabase-community/supabase-csharp/issues/375)) ([07b6bfe](https://github.com/supabase-community/supabase-csharp/commit/07b6bfea86beb232bae41d1941dfbbde2780b259))
* **postgrest:** migrate from Newtonsoft.Json to System.Text.Json ([fe5364b](https://github.com/supabase-community/supabase-csharp/commit/fe5364b5598cb48dc73536a409da05162361fd11))
* **quality-gate:** mark public API shipped after release ([#403](https://github.com/supabase-community/supabase-csharp/issues/403)) ([cd77655](https://github.com/supabase-community/supabase-csharp/commit/cd77655242acfddf6ee75d18c340556171e6523d))
* **realtime:** add retry/backoff and injectable HttpClient support ([#382](https://github.com/supabase-community/supabase-csharp/issues/382)) ([252a0d0](https://github.com/supabase-community/supabase-csharp/commit/252a0d09caa1d542e03e24d305678cbc9e79cbf7))
* **realtime:** migrate from Newtonsoft.Json to System.Text.Json ([c6767dc](https://github.com/supabase-community/supabase-csharp/commit/c6767dcdf72196b8bb3e3800857d1998d8f76f4a))
* **storage:** add retry/backoff and injectable HttpClient support ([#381](https://github.com/supabase-community/supabase-csharp/issues/381)) ([b81b7f7](https://github.com/supabase-community/supabase-csharp/commit/b81b7f7763cfe127b192d3715c1b534e38a7b267))
* **storage:** expose service error code ([#380](https://github.com/supabase-community/supabase-csharp/issues/380)) ([1da90f9](https://github.com/supabase-community/supabase-csharp/commit/1da90f9ae0435d3e92138cb45d0ffb6d1452c3ba))
* **storage:** migrate from Newtonsoft.Json to System.Text.Json ([#358](https://github.com/supabase-community/supabase-csharp/issues/358)) ([673970c](https://github.com/supabase-community/supabase-csharp/commit/673970c93da740ddb9ff5dbcd4b87b13167f42ae))
* **supabase:** add retry/backoff and injectable HttpClient support ([#383](https://github.com/supabase-community/supabase-csharp/issues/383)) ([95946de](https://github.com/supabase-community/supabase-csharp/commit/95946deeeb49a39c3832cbe3b2a01362f6f139d5))
* **supabase:** migrate from Newtonsoft.Json to System.Text.Json ([#360](https://github.com/supabase-community/supabase-csharp/issues/360)) ([1915bf1](https://github.com/supabase-community/supabase-csharp/commit/1915bf182d00dc446337dee48339b9436016d027))
* **supabase:** support publishable and secret API keys ([#397](https://github.com/supabase-community/supabase-csharp/issues/397)) ([66a5fd3](https://github.com/supabase-community/supabase-csharp/commit/66a5fd3ef0daf18ff6985199670095af0405e36d))


### Bug Fixes

* **gotrue:** keep persisted sessions across restarts and network failures ([#394](https://github.com/supabase-community/supabase-csharp/issues/394)) ([ad25352](https://github.com/supabase-community/supabase-csharp/commit/ad253524aab57815f9f4fdbf9f797efa03546f23))
* **gotrue:** keep sessions the sign-in and refresh paths do not own ([#405](https://github.com/supabase-community/supabase-csharp/issues/405)) ([18c3882](https://github.com/supabase-community/supabase-csharp/commit/18c3882b7219ebed7cac62679fe67e960c2c1ab4))
* **gotrue:** resolve provider URL when linking an identity ([#391](https://github.com/supabase-community/supabase-csharp/issues/391)) ([1bb1ef5](https://github.com/supabase-community/supabase-csharp/commit/1bb1ef50a4e8ee15450e0eedec91034e6072d498))
* **gotrue:** send apikey header on standalone admin/stateless authed calls ([#401](https://github.com/supabase-community/supabase-csharp/issues/401)) ([b1a60c0](https://github.com/supabase-community/supabase-csharp/commit/b1a60c0975b83f9e422f228ca5ca77e8c1740c7c))
* **gotrue:** stop sending OAuth state to /authorize ([#388](https://github.com/supabase-community/supabase-csharp/issues/388)) ([afa5ff3](https://github.com/supabase-community/supabase-csharp/commit/afa5ff3396f7ab5e0f8b1e44690c9f98273dfc9f))
* **postgrest:** drop the '.' before nested and/or groups ([#389](https://github.com/supabase-community/supabase-csharp/issues/389)) ([f29bc5b](https://github.com/supabase-community/supabase-csharp/commit/f29bc5b2b6f9829766fef31cb82848fa9ac09805))
* **postgrest:** return deleted rows from parameterless Delete ([#342](https://github.com/supabase-community/supabase-csharp/issues/342)) ([a7ef38c](https://github.com/supabase-community/supabase-csharp/commit/a7ef38cedd849c7ad0994140b936c7b62b7644e6)), closes [#334](https://github.com/supabase-community/supabase-csharp/issues/334)
* **postgrest:** throw on multi-row Single() result instead of returning null ([#346](https://github.com/supabase-community/supabase-csharp/issues/346)) ([52985c2](https://github.com/supabase-community/supabase-csharp/commit/52985c27b56071bb6b12ba147779af033dbd9a86))
* **realtime:** send access_token in channel join frame for RLS-authorized joins ([0cb3de8](https://github.com/supabase-community/supabase-csharp/commit/0cb3de8cb6e7e3fd7b11fc252b6fb282fffbd82c))
* **realtime:** throw exception when updating postgres_changes after channel joins ([#385](https://github.com/supabase-community/supabase-csharp/issues/385)) ([190b8be](https://github.com/supabase-community/supabase-csharp/commit/190b8be46bc94e05d2171d30a289c85756dcaf40))
* **storage:** percent-encode object key in CDN purge urls ([#384](https://github.com/supabase-community/supabase-csharp/issues/384)) ([710eb59](https://github.com/supabase-community/supabase-csharp/commit/710eb59fbf994de8a9fe4106e9995b140f03346d))


### Build System

* retarget packages to netstandard2.1 ([#344](https://github.com/supabase-community/supabase-csharp/issues/344)) ([41ac485](https://github.com/supabase-community/supabase-csharp/commit/41ac485682af185c12904b451a72b28039b21eaa))

## [1.6.0](https://github.com/supabase-community/supabase-csharp/compare/v1.5.0...v1.6.0) (2026-08-07)


### Features

* bump Supabase dependencies ([#301](https://github.com/supabase-community/supabase-csharp/issues/301)) ([91c35d2](https://github.com/supabase-community/supabase-csharp/commit/91c35d23c7906f9f7662411fca99161791a87af2))


### Bug Fixes

* match auth header names case-insensitively (enables developer override) ([#295](https://github.com/supabase-community/supabase-csharp/issues/295)) ([ac057a2](https://github.com/supabase-community/supabase-csharp/commit/ac057a2d4b3abb4b7ed916e004110db79881dc9a))

## [1.5.0](https://github.com/supabase-community/supabase-csharp/compare/v1.4.0...v1.5.0) (2026-07-30)


### Features

* bump Supabase dependencies ([#293](https://github.com/supabase-community/supabase-csharp/issues/293)) ([6658bc2](https://github.com/supabase-community/supabase-csharp/commit/6658bc21c2312d0309b25be5c84722770a0c6f52))

## [1.4.0](https://github.com/supabase-community/supabase-csharp/compare/v1.3.0...v1.4.0) (2026-07-23)


### Features

* expose aggregated telemetry source names for OpenTelemetry ([#285](https://github.com/supabase-community/supabase-csharp/issues/285)) ([bc29898](https://github.com/supabase-community/supabase-csharp/commit/bc29898d89d7d98b4f2d4e31a0c64678a9672210))

## [1.3.0](https://github.com/supabase-community/supabase-csharp/compare/v1.2.0...v1.3.0) (2026-07-20)


### Features

* wire Realtime's Postgrest client automatically so models from postgres_changes support Update/Delete ([#282](https://github.com/supabase-community/supabase-csharp/issues/282)) ([584cc1c](https://github.com/supabase-community/supabase-csharp/commit/584cc1c4589d4162d73deb8b487d36cab1f96333))

## [1.2.0](https://github.com/supabase-community/supabase-csharp/compare/v1.1.2...v1.2.0) (2026-07-16)


### Features

* add dependabot ([#202](https://github.com/supabase-community/supabase-csharp/issues/202)) ([e04cc98](https://github.com/supabase-community/supabase-csharp/commit/e04cc988b45c1d8ab29bbab41a5aac3c19877e81))
* add sdk compliance file for capabilities matrix ([#267](https://github.com/supabase-community/supabase-csharp/issues/267)) ([3fad62f](https://github.com/supabase-community/supabase-csharp/commit/3fad62f9bc8edad8abec2ba5c06dd504e5e78630))
* add support for trusted publishing ([#276](https://github.com/supabase-community/supabase-csharp/issues/276)) ([5eefb2c](https://github.com/supabase-community/supabase-csharp/commit/5eefb2cb486861cc6117d69584fd4ac470abf897))


### Bug Fixes

* correct csproj filename typo in release-please config ([#274](https://github.com/supabase-community/supabase-csharp/issues/274)) ([4884c6e](https://github.com/supabase-community/supabase-csharp/commit/4884c6eef5a4a535d3c76e6ffe831e5fa8f00008))
* lower Newtonsoft.Json minimum version to 13.0.2 ([#275](https://github.com/supabase-community/supabase-csharp/issues/275)) ([d2233e2](https://github.com/supabase-community/supabase-csharp/commit/d2233e256217e59c22ef76edc93c9b682673d4c5))

## [1.1.2](https://github.com/supabase-community/supabase-csharp/compare/v1.1.1...v1.1.2) (2025-07-07)


### Bug Fixes

* 14 - Update gotrue-csharp@2.3.0 ([183a30f](https://github.com/supabase-community/supabase-csharp/commit/183a30f6c879edbe1001bb750878edc185257ccd))
* 5 ([1d30b7b](https://github.com/supabase-community/supabase-csharp/commit/1d30b7bbf953be8e9f34a2cbfee3f2257c084001))

## 1.1.1 - 2024-07-27

- Support for passing Headers specified in `ClientOptions` to `Supabase.Realtime` Client.
- Update dependency: `Supabase.Gotrue@6.0.3`
    - [Re: 105](https://github.com/supabase-community/gotrue-csharp/pull/105) Add admin calls for MFA. Big thanks
      to [@michaelschattgen](https://github.com/michaelschattgen).
- Update dependency: `Supabase.Realtime@7.0.2`
    - Updates Dependency: `Websocket.Client@5.1.2`
    - Updates Dependency: `Supabase.Postgrest@4.0.3`
    - [Re:#167](https://github.com/supabase-community/supabase-csharp/issues/167) Adds support for
      specifying `GetHeaders` on the `RealtimeClient` which are included on the initial request to the server to
      establish websocket connection.

## 1.1.0 - 2024-07-25

- Supports passing Headers specified in `ClientOptions` to child apis.
- Drop support for `netstandard2.0` - `Supabase` now targets `netstandard2.1`.
- Update dependency: `Supabase.Gotrue@6.0.2`
    - [Re: 103](https://github.com/supabase-community/gotrue-csharp/pull/103) Add support for MFA signup and login
      flows. Huge thanks to [@michaelschattgen](https://github.com/michaelschattgen) for this implementation!
    - [Re: #102](https://github.com/supabase-community/gotrue-csharp/pull/102) Add ExchangeCodeForSession to
      StatelessClient. Thanks [@alexbakker](https://github.com/alexbakker)!
    - Major: Change to targeting framework to `netstandard2.1`
        - [Re: #99](https://github.com/supabase-community/gotrue-csharp/pull/99) Use a CSPRNG to generate the code
          verifier. Thanks [@alexbakker](https://github.com/alexbakker)!
    - [Re: #101](https://github.com/supabase-community/gotrue-csharp/pull/101) Ban user functionality.
      Thanks [@celestebyte](https://github.com/celestebyte)!

## 1.0.5 - 2024-06-29

- Update dependency: `Supabase.Storage@2.0.2`
- Update dependency: `Supabase.Gotrue@5.0.6`
    - [Re: #98](https://github.com/supabase-community/gotrue-csharp/pull/98) Introduces `VerifyTokenHash` to support the
      PKCE flow for email signup. Thanks [@alexbakker](https://github.com/alexbakker)!

## 1.0.4 - 2024-06-11

- Update dependency: `Supabase.Gotrue@5.0.5`
    - Allow for scoped `SignOut`. Thanks [@AndrewKahr](https://github.com/AndrewKahr)!
    - Various minor SSO fixes. Thanks [@Rycko1](https://github.com/Rycko1)!
    - Implement `SignInWithSSO`. Huge thank you to [@Rycko1](https://github.com/Rycko1)!
- Update dependency `Supabase.Postgrest@4.0.3`
    - Re: [#97](https://github.com/supabase-community/postgrest-csharp/pull/97) Fix set null value on string property.
      Thanks [@alustrement-bob](https://github.com/alustrement-bob)!

## 1.0.3 - 2024-05-22

- Update dependency: `Supabase.Gotrue@5.0.2`
    - Add missing properties (`ProviderRefreshToken` and `ProviderToken`) to `Session` object to reflect current state
      of `auth-js`
- Update dependency: `Supabase.Realtime@7.0.1`
    - Re: [#47](https://github.com/supabase-community/realtime-csharp/issues/47) Return a Task from `Track`
      and `Untrack`
      methods

## 1.0.2 - 2024-05-16

- Update dependency: `Supabase.Postgrest@4.0.2`
    - Re: [#96](https://github.com/supabase-community/postgrest-csharp/pull/96) Set `ConfigureAwait(false)` the response
      to
      prevent deadlocking applications. Thanks [@pur3extreme](https://github.com/pur3extreme)!
- Update dependency: `Supabase.Gotrue@5.0.1`
    - Re: [#96](https://github.com/supabase-community/postgrest-csharp/pull/96) Set `ConfigureAwait(false)` the response
      to
      prevent deadlocking applications. Thanks [@pur3extreme](https://github.com/pur3extreme)!
- Update dependency: `Supabase.Storage@2.0.1`
    - Re: [#15](https://github.com/supabase-community/storage-csharp/issues/15)
      and [#16](https://github.com/supabase-community/storage-csharp/pull/16)
      Fix CreateSignedUrl with TransformOptions. Thanks [@alustrement-bob](https://github.com/alustrement-bob)!

## 1.0.1 - 2024-05-07

- Update dependency: `Supabase.Postgrest@4.0.1`
    - Re: [#92](https://github.com/supabase-community/postgrest-csharp/issues/92) Changes `IPostgrestTable<>` contract
      to return the interface rather than a concrete type.

## 1.0.0 - 2024-04-21

- Assembly Name has been changed to `Supabase.dll`
- Update dependency: `Supabase.Postgrest@4.0.0`
    - [MAJOR] Moves namespaces from `Postgrest` to `Supabase.Postgrest`
    - Re: [#135](https://github.com/supabase-community/supabase-csharp/issues/135) Update nuget package
      name `postgrest-csharp` to `Supabase.Postgrest`
- Update dependency: `Supabase.Gotrue@5.0.0`
    - Re: [#135](supabase-community/supabase-csharp#135) Update nuget package name `gotrue-csharp` to `Supabase.Gotrue`
    - Re: [#89](https://github.com/supabase-community/gotrue-csharp/issues/89), Only add `access_token` to request body
      when it is explicitly declared.
    - [MINOR] Re: [#89](https://github.com/supabase-community/gotrue-csharp/issues/89) Update signature
      for `SignInWithIdToken` which adds an optional `accessToken` parameter, update doc comments, and
      call `DestroySession` in method
    - Re: [#88](https://github.com/supabase-community/gotrue-csharp/issues/88), Add `IsAnonymous` property to `User`
    - Re: [#90](https://github.com/supabase-community/gotrue-csharp/issues/90) Implement `LinkIdentity`
      and `UnlinkIdentity`
- Update dependency: `Supabase.Realtime@7.0.0`
    - Merges [#45](https://github.com/supabase-community/realtime-csharp/pull/45) - Updating
      the `Websocket.Client@5.1.1`
    - Re: [#135](https://github.com/supabase-community/supabase-csharp/issues/135) Update nuget package
      name `realtime-csharp` to `Supabase.Realtime`
- Update dependency: `Supabase.Storage@2.0.0`
    - Re: [#135](https://github.com/supabase-community/supabase-csharp/issues/135) Update nuget package
      name `storage-csharp` to `Supabase.Storage`
- Update dependency: `Supabase.Functions@2.0.0`
    - Re: [#135](https://github.com/supabase-community/supabase-csharp/issues/135) Update nuget package
      name `functions-csharp` to `Supabase.Functions`
- Update dependency: `Supabase.Core@1.0.0`
    - Re: [#135](https://github.com/supabase-community/supabase-csharp/issues/135) Update nuget package
      name `supabase-core`
      to `Supabase.Core`
- Adds comments to the remaining undocumented code.

## 0.16.2 - 2024-04-02

- Update dependency: `gotrue-csharp@4.2.7`
    - [#88](https://github.com/supabase-community/gotrue-csharp/issues/88) Implement `signInAnonymously` from the JS
      client
    - Include additional 3rd party providers in constants.

## 0.16.1 - 2024-03-15

- Update dependency: `postgrest-csharp@3.5.1`
    - Re: [#147](https://github.com/supabase-community/supabase-csharp/issues/147) - Supports `Rpc` specifying a generic
      type for its return.

## 0.16.0 - 2024-03-12

- Update dependency: `postgrest-csharp@3.5.0`
    - Re: [#78](https://github.com/supabase-community/postgrest-csharp/issues/78), Generalize query filtering creation
      in `Table` so that it matches new generic signatures.
    - Move from `QueryFilter` parameters to a more generic `IPosgrestQueryFilter` to support constructing new
      QueryFilters from a LINQ expression.
        - Note: Lists of `QueryFilter`s will now need to be defined
          as: `new List<IPostgrestQueryFilter> { new QueryFilter(), ... }`
    - Adjust serialization of timestamps within a `QueryFilter` to support `DateTime` and `DateTimeOffset` using the
      ISO-8601 (https://stackoverflow.com/a/115002)
- Update dependency: `functions-csharp@1.3.2`
    - Re: [#5](https://github.com/supabase-community/functions-csharp/issues/5) Add support for specifying Http Timeout
      on a function call by adding `HttpTimeout` to `InvokeFunctionOptions`

## 0.15.0 - 2024-01-08

- Update Dependency: `gotrue-csharp@4.2.6`
    - [#83](https://github.com/supabase-community/gotrue-csharp/pull/83) Replaces JWTDecoder package with
      System.IdentityModel.Tokens.Jwt. Thanks [@FantasyTeddy](https://github.com/FantasyTeddy)!
- Update Dependency: `postgrest-csharp@3.4.1`
    - Re: [#85](https://github.com/supabase-community/postgrest-csharp/issues/85) Fixes problem when using multiple
      .Order()
      methods by merging [#86](https://github.com/supabase-community/postgrest-csharp/pull/86).
      Thanks [@hunsra](https://github.com/hunsra)!
    - Re: [#81](https://github.com/supabase-community/postgrest-csharp/issues/81)
        - [Minor] Removes `IgnoreOnInsert`and `IgnoreOnUpdate` from `ReferenceAttribute` as changing these properties
          to `false` does not currently provide the expected functionality.
        - Fixes `Insert` and `Update` not working on models that have `Reference` specified on a property with a
          non-null
          value.

## 0.14.0 - 2023-12-15

- Update Dependency: `gotrue-csharp@4.2.5`
    - [#82](https://github.com/supabase-community/gotrue-csharp/issues/81) - Implements #82 - Creates a `GenerateLink`
      method on the `AdminClient` that supports `signup`, `invite`, `magiclink`, `recovery`, `email_change_new`
      and `email_change_current`
    - [#81](https://github.com/supabase-community/gotrue-csharp/issues/81) - Adds `InviteUserByEmailOptions` as a
      parameter to the Gotrue Admin Client
- Update Dependency: `postgrest-csharp@3.3.0`
    - Re: [#78](https://github.com/supabase-community/postgrest-csharp/issues/78) Updates signatures for `Not`
      and `Filter` to include generic types for a better development experience.
    - Updates internal generic type names to be more descriptive.
    - Add support for LINQ predicates on `Table<TModel>.Not()` signatures

## 0.13.7 - 2023-11-13

- Update Dependency: `postgrest-csharp@3.2.10`
    - Re: [#76](https://github.com/supabase-community/postgrest-csharp/issues/76) Removes the
      incorrect `ToUniversalTime` conversion in the LINQ `Where` parser.

## 0.13.6 - 2023-10-12

- Update Dependency: `gotrue-csharp@4.2.3`
    - Re: [#80](https://github.com/supabase-community/gotrue-csharp/pull/80) Fixes `Session.Expires()` not being
      calculated correctly. Thanks [@dayjay](https://github.com/Dayjay)!

## 0.13.5 - 2023-10-09

- Update Dependency: `postgrest-csharp@3.2.9`
    - Re: [supabase-csharp#115](https://github.com/supabase-community/supabase-csharp/discussions/115) Additional
      support for a model referencing another model with multiple foreign keys.
    - Re: [supabase-csharp#115](https://github.com/supabase-community/supabase-csharp/discussions/115) Adds support for
      multiple references attached to the same model (foreign keys) on a single C# Model.

## 0.13.4 - 2023-10-08

- Update Dependency: `gotrue-csharp@4.2.2`
    - Re: [#78](https://github.com/supabase-community/gotrue-csharp/issues/78) - Implements PKCE flow support
      for `ResetPasswordForEmail`.

## 0.13.3 - 2023-09-15

- Re: [#107](https://github.com/supabase-community/supabase-csharp/issues/107) - removes Realtime socket being
  disconnected on a User sign-out - only the subscriptions should be removed.

## 0.13.2 - 2023-09-15

- Update dependency: `postgrest-csharp@3.2.7`
    - Implements a `TableWithCache` for `Get` requests that can pull reactive Models from cache before making a remote
      request.
    - Re: [supabase-csharp#85](https://github.com/supabase-community/supabase-csharp/issues/85) Includes sourcelink
      support.
    - Re: [#75](https://github.com/supabase-community/postgrest-csharp/pull/75) Fix issue with marshalling of stored
      procedure arguments. Big thank you to [@corrideat](https://github.com/corrideat)!

## 0.13.1 - 2023-08-26

- Update dependency: `supabase-storage-csharp@1.4.0`
    - Fixes [#11](https://github.com/supabase-community/storage-csharp/issues/11) - Which implements
      missing `SupabaseStorageException` on failure status codes for `Upload`, `Download`, `Move`, `CreateSignedUrl`
      and `CreateSignedUrls`.

## 0.13.0 - 2023-08-26

- Update dependency: `gotrue-csharp@4.2.1`
    - [#74](https://github.com/supabase-community/gotrue-csharp/pull/74) - Fixes bug where token refresh interval was
      not honored by client. Thanks [@slater1](https://github.com/slater1)!
    - **Minor Breaking changes:** [#72](https://github.com/supabase-community/gotrue-csharp/pull/72) - Fixes
      Calling `SetAuth` does not actually set Authorization Headers for subsequent requests by implementing `SetSession`
        - Removes `RefreshToken(string refreshToken)` and `SetAuth(string accessToken` in favor
          of `SetSession(string accessToken, string refreshToken)`
        - Makes `RefreshAccessToken` require `accessToken` and `refreshToken` as parameters - overrides the
          authorization
          headers to use the supplied token
        - Migrates project internal times to use `DateTime.UtcNow` over `DateTime.Now`.

## 0.12.2 - 2023-07-28

- Update dependency: `realtime-csharp@6.0.4`
    - Fixes [#29](https://github.com/supabase-community/realtime-csharp/issues/29) Where the Realtime client could
      disconnect from channels after a few hours and fail to reconnect by removing the case where the `IsSubscribe` flag
      is flipped when encountering a channel error.
- Update dependency: `postgrest-csharp@3.2.5`
    - Re: [supabase-community/supabase-csharp#81](https://github.com/supabase-community/supabase-csharp/discussions/81):
      Clarifies `ReferenceAttribute` by changing `shouldFilterTopLevel` to `useInnerJoin` and adds an additional
      constructor for `ReferenceAttribute` with a shortcut for specifying the `JoinType`

## 0.12.1 - 2023-06-29

- Update dependency: `gotrue-csharp@4.1.1`
    - [#68](https://github.com/supabase-community/gotrue-csharp/pull/68) Changes Network Status to use the interface
      instead of client
- Update dependency: `postgrest-csharp@3.2.4`
    - [#70](https://github.com/supabase-community/postgrest-csharp/pull/70) Minor Unity related fixes

## 0.12.0 - 2023-06-25

- Update dependency: `gotrue-csharp@4.1.0`
    - **Minor** [#66](https://github.com/supabase-community/gotrue-csharp/pull/66) - Separates out Admin JWT
      functionality into a separate `AdminClient`
    - [#67](https://github.com/supabase-community/gotrue-csharp/pull/67) - Adds shutdown method which terminates the
      background refresh threads.
    - Movement of much of the documentation for methods out of their classes and into their interfaces.
    - Language features locked to C#9
- Update dependency: `postgrest-csharp@3.2.3`
    - [#69](https://github.com/supabase-community/postgrest-csharp/pull/69) Locks language version to C#9
    - [#68](https://github.com/supabase-community/postgrest-csharp/pull/68) Makes RPC parameters optional

Thanks [@wiverson](https://github.com/wiverson) for the work in this release!

## 0.11.1 - 2023-06-10

- Update dependencies: `functions-csharp@1.3.1`, `gotrue-csharp@4.0.4`, `postgrest-csharp@3.2.2`,
  `realtime-csharp@6.0.3`, `supabase-storage-csharp@1.3.2`, `supabase-core@0.0.3`
    - Namespaces assembly names to make them unique among other dependencies, i.e: `Core.dll`
      becomes `Supabase.Core.dll` which will hopefully prevent future collisions.

## 0.11.0 - 2023-05-24

- Update dependency: postgrest-csharp@3.2.0
    - General codebase and QOL improvements. Exceptions are generally thrown through `PostgrestException` now instead
      of `Exception`. A `FailureHint.Reason` is provided with failures if possible to parse.
    - `AddDebugListener` is now available on the client to help with debugging
    - Merges [#65](https://github.com/supabase-community/postgrest-csharp/pull/65) Cleanup + Add better exception
      handling
    - Merges [#66](https://github.com/supabase-community/postgrest-csharp/pull/66) Local test Fixes
    - Fixes [#67](https://github.com/supabase-community/postgrest-csharp/issues/67) Postgrest Reference attribute is
      producing StackOverflow for circular references
- Update dependency: gotrue-csharp@4.0.2
    - [#58](https://github.com/supabase-community/gotrue-csharp/issues/58) - Add support for the `reauthentication`
      endpoint which allows for secure password changes.
- Update dependency: realtime-csharp@6.0.1
    - Updates publishing action for future packages, includes README and icon.
    - Merges [#28](https://github.com/supabase-community/realtime-csharp/pull/28)
      and [#30](https://github.com/supabase-community/realtime-csharp/pull/30)
    - The realtime client now takes a "fail-fast" approach. On establishing an initial connection, client will throw
      a `RealtimeException` in `ConnectAsync()` if the socket server is unreachable. After an initial connection has
      been
      established, the **client will continue attempting reconnections indefinitely until disconnected.**
    - [Major, New] C# `EventHandlers` have been changed to `delegates`. This should allow for cleaner event data access
      over
      the previous subclassed `EventArgs` setup. Events are scoped accordingly. For example, the `RealtimeSocket` error
      handlers will receive events regarding socket connectivity; whereas the `RealtimeChannel` error handlers will
      receive
      events according to `Channel` joining/leaving/etc. This is implemented with the following methods prefixed by (
      Add/Remove/Clear):
        - `RealtimeBroadcast.AddBroadcastEventHandler`
        - `RealtimePresence.AddPresenceEventHandler`
        - `RealtimeSocket.AddStateChangedHandler`
        - `RealtimeSocket.AddMessageReceivedHandler`
        - `RealtimeSocket.AddHeartbeatHandler`
        - `RealtimeSocket.AddErrorHandler`
        - `RealtimeClient.AddDebugHandler`
        - `RealtimeClient.AddStateChangedHandler`
        - `RealtimeChannel.AddPostgresChangeHandler`
        - `RealtimeChannel.AddMessageReceivedHandler`
        - `RealtimeChannel.AddErrorHandler`
        - `Push.AddMessageReceivedHandler`
    - [Major, new] `ClientOptions.Logger` has been removed in favor of `Client.AddDebugHandler()` which allows for
      implementing custom logging solutions if desired.
        - A simple logger can be set up with the following:
      ```c#
      client.AddDebugHandler((sender, message, exception) => Debug.WriteLine(message));
      ```
    - [Major] `Connect()` has been marked `Obsolete` in favor of `ConnectAsync()`
    - Custom reconnection logic has been removed in favor of using the built-in logic from `Websocket.Client@4.6.1`.
    - Exceptions that are handled within this library have been marked as `RealtimeException`s.
    - The local, docker-composed test suite has been brought back (as opposed to remotely testing on live supabase
      servers)
      to test against.
    - Comments have been added throughout the entire codebase and an `XML` file is now generated on build.

## 0.10.0 - 2023-05-14

- Changes options to require `Supabase.SupabaseOptions.SessionPersistor` from using `ISupabaseSessionHandler`
  to `IGotrueSessionPersistance<Session>` (these are now synchronous operations).
- Update dependency: gotrue-csharp@4.0.1
    - [#60](https://github.com/supabase-community/gotrue-csharp/pull/60) - Add interfaces, bug fixes, additional error
      reason detection. Thanks [@wiverson](https://github.com/wiverson)!
    - [#57](https://github.com/supabase-community/gotrue-csharp/pull/57) Refactor exceptions, code cleanup, and move to
      delegate auth state changes
        - Huge thank you to [@wiverson](https://github.com/wiverson) for his help on this refactor and release!
        - Changes
            - Exceptions have been simplified to a single `GotrueException`. A `Reason` field has been added
              to `GotrueException` to clarify what happened. This should also be easier to manage as the Gotrue
              server API & messages evolve.
            - The session delegates for `Save`/`Load`/`Destroy` have been simplified to no longer require `async`.
            - Console logging in a few places (most notable the background refresh thread) has been removed
              in favor of a notification method. See `Client.AddDebugListener()` and the test cases for examples.
              This will allow you to implement your own logging strategy (write to temp file, console, user visible
              err console, etc).
            - The client now more reliably emits AuthState changes.
            - There is now a single source of truth for headers in the stateful Client - the `Options` headers.
        - New feature:
            - Added a `Settings` request to the stateless API only - you can now query the server instance to
              determine if it's got the settings you need. This might allow for things like a visual
              component in a tool to verify the GoTrue settings are working correctly, or tests that run differently
              depending on the server configuration.
        - Implementation notes:
            - Test cases have been added to help ensure reliability of auth state change notifications
              and persistence.
            - Persistence is now managed via the same notifications as auth state change

## 0.9.1 - 2023-04-28

- Update dependency: gotrue-csharp@3.1.1
    - Implements `SignInWithIdToken` for Apple/Google signing from LW7. A HUGE thank you
      to [@wiverson](https://github.com/wiverson)!
- Update dependency: realtime-csharp@5.0.5
    - Re: [#27](https://github.com/supabase-community/realtime-csharp/issues/27) `PostgresChangesOptions` was not
      setting `listenType` in constructor. Thanks [@Kuffs2205](https://github.com/Kuffs2205)
- Update dependency: supabase-storage-csharp@1.2.10
    - Re: [#7](https://github.com/supabase-community/storage-csharp/issues/7) Implements a `DownloadPublicFile` method.

## 0.9.0 - 2023-04-12

- Update dependency: gotrue-csharp@3.1.0
    - [Minor] Implements PKCE auth flow. SignIn using a provider now returns an instance of `ProviderAuthState` rather
      than a `string`.

- Update dependency: supabase-storage-csharp@1.2.9
    - Implements storage features from LW7:
        - feat: custom file size limit and mime types at bucket
          level [supabase/storage-js#151](https://github.com/supabase/storage-js/pull/151) file size and mime type
          limits per bucket
        - feat: quality option, image
          transformation [supabase/storage-js#145](https://github.com/supabase/storage-js/pull/152) quality option for
          image transformations
        - feat: format option for webp
          support [supabase/storage-js#142](https://github.com/supabase/storage-js/pull/142) format option for image
          transformation

## 0.8.8 - 2023-03-29

- Update dependency: gotrue-csharp@3.0.6
    - Supports adding `SignInOptions` (i.e. `RedirectTo`) on `OAuth Provider` SignIn requests.

## 0.8.7 - 2023-03-23

- Update dependency: realtime-csharp@5.0.4
    - Re: [#26](https://github.com/supabase-community/realtime-csharp/pull/26) - Fixes Connect() not returning callback
      result when the socket isn't null. Thanks [@BlueWaterCrystal](https://github.com/BlueWaterCrystal)!

## 0.8.6 - 2023-03-23

- Update dependency: supabase-storage-csharp@1.2.8
    - [Merge #5](https://github.com/supabase-community/storage-csharp/pull/5) Added search string as an optional search
      parameter. Thanks [@ElectroKnight22](https://github.com/ElectroKnight22)!

## 0.8.5 - 2023-03-10

- Update dependency: realtime-csharp@5.0.3
    - Re: [#25](https://github.com/supabase-community/realtime-csharp/issues/25) - Support Channel being resubscribed
      after having been unsubscribed, fixes rejoin timer being erroneously called on channel `Unsubscribe`.
      Thanks [@Kuffs2205](https://github.com/Kuffs2205)!

## 0.8.4 - 2023-03-03

- Update dependency: supabase-storage-csharp@1.2.7
    - Re: [#4](https://github.com/supabase-community/storage-csharp/issues/4) Implementation for `ClientOptions` which
      supports specifying Upload, Download, and Request timeouts.
- Update dependency: realtime-csharp@5.0.2
    - Re: [#24](https://github.com/supabase-community/realtime-csharp/issues/24) - Fixes join failing until reconnect
      happened + adds access token push on channel join. Big thank you to [@Honeyhead](https://github.com/honeyhead) for
      the help debugging and identifying!

## 0.8.3 - 2023-02-26

- Update dependency: supabase-storage-csharp@1.2.5
    - Provides fix
      for [supabase-community/supabase-csharp#54](https://github.com/supabase-community/supabase-csharp/issues/54) -
      Dynamic headers were always being overwritten by initialized token headers, so the storage client would not
      receive user's access token as expected.
    - Provides fix for upload progress not reporting
      in [supabase-community/storage-csharp#3](https://github.com/supabase-community/storage-csharp/issues/3)
- Update dependency: gotrue-csharp@3.0.5
    - Fixes [#44](https://github.com/supabase-community/gotrue-csharp/issues/44) - refresh timer should automatically
      reattempt (interval of 5s) for HTTP exceptions - gracefully exits on invalid refresh and triggers
      an `AuthState.Changed` event

## 0.8.2 - 2023-02-26

- Update dependency: supabase-storage-csharp@1.2.4
    - `UploadOrUpdate` now appropriately throws request exceptions

## 0.8.1 - 2023-02-06

- Update dependency: realtime-csharp@5.0.1
    - Re: [#22](https://github.com/supabase-community/realtime-csharp/issues/22) - `SerializerSettings` were not being
      passed to `PostgresChangesResponse` - Thanks [@Shenrak](https://github.com/Shenrak) for the help debugging!

## 0.8.0 - 2023-01-31

- Update dependency: realtime-csharp@5.0.0
    - Re: [#21](https://github.com/supabase-community/realtime-csharp/pull/21) Provide API for `presence`, `broadcast`
      and `postgres_changes`
        - [Major, New] `Channel.PostgresChanges` event will receive the wildcard `*` changes event,
          not `Channel.OnMessage`.
        - [Major] `Channel.OnInsert`, `Channel.OnUpdate`, and `Channel.OnDelete` now conform to the server's payload
          of `Response.Payload.**Data**`
        - [Major] `Channel.OnInsert`, `Channel.OnUpdate`, and `Channel.OnDelete` now return `PostgresChangesEventArgs`
        - [Minor] Rename `Channel` to `RealtimeChannel`
        - Supports better handling of disconnects in `RealtimeSocket` and adds a `Client.OnReconnect` event.
        - [Minor] Moves `ChannelOptions` to `Channel.ChannelOptions`
        - [Minor] Moves `ChannelStateChangedEventArgs` to `Channel.ChannelStateChangedEventArgs`
        - [Minor] Moves `Push` to `Channel.Push`
        - [Minor] Moves `Channel.ChannelState` to `Constants.ChannelState`
        - [Minor] Moves `SocketResponse`, `SocketRequest`, `SocketResponsePayload`, `SocketResponseEventArgs`,
          and `SocketStateChangedEventArgs` to `Socket` namespace.
        - [New] Adds `RealtimeBroadcast`
        - [New] Adds `RealtimePresence`
        - [Improvement] Better handling of disconnection/reconnection
- Update dependency: postgrest-csharp@3.1.3
    - Another fix for [#61](https://github.com/supabase-community/postgrest-csharp/issues/61) which futher typechecks
      nullable values.

## 0.7.2 - 2023-01-27

- Update dependency: gotrue-csharp@3.0.4
    - Makes `Session.CreatedAt` a publicly settable property, which should fix incorrect dates on retrieved `Session`s.
- Update dependency: postgrest-csharp@3.1.2
    - Fix [#61](https://github.com/supabase-community/postgrest-csharp/issues/61) which did not correctly parse
      Linq `Where` when encountering a nullable type.
    - Add missing support for transforming for `== null` and `!= null`

## 0.7.1 - 2023-01-17

- Update dependency: postgrest-csharp@3.1.1
    - Fix issue from supabase-community/supabase-csharp#48 where boolean model properties would not be evaluated in
      predicate expressions

## 0.7.0 - 2023-01-16

- Update dependency: postgrest-csharp@3.1.0
    - [Minor] Breaking API Change: `PrimaryKey` attribute defaults to `shouldInsert: false` as most uses will have the
      Database generate the primary key.
    - Merged [#60](https://github.com/supabase-community/postgrest-csharp/pull/60) which Added linq support
      for `Select`, `Where`, `OnConflict`, `Columns`, `Order`, `Update`, `Set`, and `Delete`

## 0.6.2 - 2022-11-22

- Update dependency: postgrest-csharp@3.0.4
    - `GetHeaders` is now passed to `ModeledResponse` and `BaseModel` so that the default `Update` and `Delete` methods
      use the latest credentials
    - `GetHeaders` is used in `Rpc` calls (re: [#39](https://github.com/supabase-community/supabase-csharp/issues/39))

## 0.6.1 - 2022-11-12

- [Hotfix] `GetHeaders` was not passing properly to `SupabaseTable` and `Gotrue.Api`

## 0.6.0 - 2022-11-12

[BREAKING CHANGES]

- `Client` is no longer a singleton, singleton interactions (if desired) are left to the developer to implement.
- `Client` supports injection of dependent clients after initialization via property:
    - `Auth`
    - `Functions`
    - `Realtime`
    - `Postgrest`
    - `Storage`
- `SupabaseModel` contains no logic but remains for backwards compatibility. (Marked `Obsolete`)
- `ClientOptions.ShouldInitializeRealtime` was removed (no longer auto initialized)
- `ClientOptions` now references an `ISupabaseSessionHandler` which specifies expected functionality for session
  persistence on Gotrue (replaces `ClientOptions.SessionPersistor`, `ClientOptions.SessionRetriever`,
  and `ClientOptions.SessionDestroyer`).
- `supabase-csharp` and all child libraries now have support `nullity`

Other Changes:

- Update dependency: functions-csharp@1.2.1
- Update dependency: gotrue-csharp@3.0.2
- Update dependency: postgrest-csharp@3.0.2
- Update dependency: realtime-csharp@4.0.1
- Update dependency: supabase-storage-csharp@1.2.3
- Update dependency: supabase-core@0.0.2

Big thank you to [@veleek](https://github.com/veleek) for his insight into these changes.

Re: [#35](https://github.com/supabase-community/supabase-csharp/issues/35), [#34](https://github.com/supabase-community/supabase-csharp/issues/34), [#23](https://github.com/supabase-community/supabase-csharp/issues/23), [#36](https://github.com/supabase-community/supabase-csharp/pull/36)

## 0.5.3 - 2022-10-11

- Update dependency: postgrest-csharp@2.1.0
    - [Minor] Breaking API change: Remove `BaseModel.PrimaryKeyValue` and `BaseModel.PrimaryKeyColumn` in favor of
      a `PrimaryKey` dictionary with support for composite keys.
    - Re: [#48](https://github.com/supabase-community/postgrest-csharp/issues/48) - Add support for derived models
      on `ReferenceAttribute`
    - Re: [#49](https://github.com/supabase-community/postgrest-csharp/issues/49) - Added `Match(T model)`

## 0.5.2 - 2022-9-13

- Update dependency: postgrest-csharp@2.0.12
    - Merged [#47](https://github.com/supabase-community/postgrest-csharp/pull/49) which added cancellation token
      support to `Table<T>` methods. Thanks [@devpikachu](https://github.com/devpikachu)!

## 0.5.1 - 2022-8-1

- Update dependency: postgrest-csharp@2.0.11
- Update dependency: supabase-storage-csharp@1.1.1

## 0.5.0 - 2022-7-17

- Update dependency: postgrest-csharp@2.0.9
- Update dependency: realtime-csharp@3.0.1
- Update dependency: supabase-storage-csharp@1.1.0
    - API Change [Breaking/Minor] Library no longer uses `WebClient` and instead leverages `HttpClient`. Progress events
      on `Upload` and `Download` are now handled with `EventHandler<float>` instead of `WebClient` EventHandlers.

## 0.4.4 - 2022-5-24

- Update dependency: gotrue-csharp@2.4.5
- Update dependency: postgrest-csharp@2.0.8

## 0.4.3 - 2022-5-13

- Update dependency: gotrue-csharp@2.4.4

## 0.4.2 - 2022-4-30

- Update dependency: gotrue-csharp@2.4.3

## 0.4.1 - 2022-4-23

- Update dependency: gotrue-csharp@2.4.2

## 0.4.0 - 2022-4-12

- Add support for functions-csharp@1.0.1, giving access to invoking Supabase's edge functions.
- Update dependency: gotrue-csharp@2.4.1

## 0.3.5 - 2022-4-11

- Update dependency: postgres-csharp@2.0.7

## 0.3.4 - 2022-03-28

- Update dependency: gotrue-csharp@2.4.0

## 0.3.3 - 2022-02-27

- Update dependency: gotrue-csharp@2.3.6
- Update dependency: supabase-storage-csharp@1.0.2

## 0.3.2 - 2022-02-18

- Update dependency: realtime-csharp@3.0.0
    - Exchange existing websocket client: [WebSocketSharp](https://github.com/sta/websocket-sharp)
      for [Marfusios/websocket-client](https://github.com/Marfusios/websocket-client) which adds support for Blazor WASM
      apps.
      Ref: [#14](https://github.com/supabase-community/realtime-csharp/pull/14)

## 0.3.1 - 2022-01-20

- Update dependency: gotrue-csharp@2.3.5
    - [#23](https://github.com/supabase-community/gotrue-csharp/pull/23) Added `redirect_url` option for MagicLink sign
      in (Thanks [@MisterJimson](https://github.com/MisterJimson))
    - [#21](https://github.com/supabase-community/gotrue-csharp/pull/21) Added SignOut method to Stateless Client (
      Thanks [@fplaras](https://github.com/fplaras))

## 0.3.0 - 2021-12-30

- Update dependency: postgrest-csharp@2.0.6
    - Add support for `NullValueHandling` to be specified on a `Column` Attribute and for it to be honored on Inserts
      and Updates. Defaults to: `NullValueHandling.Include`.
        - Implements [#38](https://github.com/supabase-community/postgrest-csharp/issues/38)
- Update dependency: realtime-csharp@2.0.8
    - Implement Upstream Realtime RLS Error Broadcast Handler
        - Implements [#12](https://github.com/supabase-community/realtime-csharp/issues/12)
    - `SocketResponse` now exposes a method: `OldModel`, that hydrates the `OldRecord` property into a model.

## 0.2.12 - 2021-12-29

- Update dependency: gotrue-csharp@2.3.3
    - `SignUp` will return a `Session` with a *populated `User` object* on an unconfirmed signup.
        - Fixes [#19](https://github.com/supabase-community/gotrue-csharp/issues/19)
        - Developers who were using a `null` check on `Session.User` will need to adjust accordingly.
- Update dependency: postgrest-csharp@2.0.5
    - Fix for [#37](https://github.com/supabase-community/postgrest-csharp/issues/37) - Return Type `minimal` would fail
      to resolve because of incorrect `Accept` headers. Added header and test to verify for future.
    - Fix for [#36](https://github.com/supabase-community/postgrest-csharp/issues/36) - Inserting/Upserting bulk records
      would fail while doing an unnecessary generic coercion.

## 0.2.11 - 2021-12-24

- Update dependency: gotrue-csharp@2.3.2 (changes CreateUser parameters to conform to `AdminUserAttributes`)
    - See [#15](https://github.com/supabase-community/supabase-csharp/issues/15)
    - See [#16](https://github.com/supabase-community/supabase-csharp/issues/16)
- Update dependency: realtime-csharp@2.0.7
    - See [#13](https://github.com/supabase-community/supabase-csharp/issues/13)

## 0.2.10 - 2021-12-23

- Update dependency: gotrue-csharp@2.3.0 (adds metadata support for user signup,
  see [#14](https://github.com/supabase/community/issues/14))

## 0.2.9 - 2021-12-9

- Separate Storage client from Supabase repo and into `storage-csharp`, `supabase-csharp` now references new repo.

## 0.2.8 - 2021-12-4

- Update gotrue-csharp to 2.2.4
    - Adds support for `ListUsers` (paginate, sort, filter), `GetUserById`, `CreateUser`, and `UpdateById`

## 0.2.7 - 2021-12-2

- Update gotrue-csharp to 2.2.3
    - Adds support for sending password resets to users.

## 0.2.6 - 2021-11-29

- Support for [#12](https://github.com/supabase-community/supabase-csharp/issues/12)
- Update realtime-csharp to 2.0.6
- Update gotrue-csharp to 2.2.2
- Add `StatelessClient` re:[#7](https://github.com/supabase-community/supabase-csharp/issues/7)
