# Changelog

## [1.1.0](https://github.com/one-man-wolf-pack/Rezultat/compare/v1.0.0...v1.1.0) (2026-12-15)


### Features

* **core:** add opt-in Result.ValueOr with a ready fallback in Rezultat.Fallbacks ([ff364f5](https://github.com/one-man-wolf-pack/Rezultat/commit/ff364f53f90f57dd7f1d122aee434db4552d7747))


### Bug Fixes

* **analyzers:** keep null-conditional assignments and report direct function-pointer calls ([d37005c](https://github.com/one-man-wolf-pack/Rezultat/commit/d37005ca9bcd86137b863d0c8252d031c051ffd6))
* **analyzers:** link RZT0001 to its README and document generated code and category ([fbe24d7](https://github.com/one-man-wolf-pack/Rezultat/commit/fbe24d7b285f37f640c7a0669064fc16330f575d))
* **assertions:** make the README examples pass under xUnit v2 and v3 and run them in both ([1f17901](https://github.com/one-man-wolf-pack/Rezultat/commit/1f179014a600878c7f4b5c4ed0449f1b2796cb22))


### Performance Improvements

* **core:** drain the Validation collection issue builder instead of copying its exact buffer ([3086a80](https://github.com/one-man-wolf-pack/Rezultat/commit/3086a80a92e99c07e1897ba8bb32bf0f503076e7))
* **core:** use a stack buffer for small-array Result.Traverse ([e9d87ee](https://github.com/one-man-wolf-pack/Rezultat/commit/e9d87ee6df5c1cb3699da2abcc147ed9bc6f2183))


### Documentation

* **core:** add an operation reference, recipes and error guidance and clarify carrier behavior ([ee0bdb8](https://github.com/one-man-wolf-pack/Rezultat/commit/ee0bdb87d54784437aa94ccd1fb8dca1366707a0))
* **core:** clarify that Traverse and Sequence may return a shared empty array as in 1.0.0 ([f72db9e](https://github.com/one-man-wolf-pack/Rezultat/commit/f72db9e6c7b1462212d85cb85b44cffd2c75a83e))
* **readme:** include shipped README and XML promises in the public contract ([5a42e38](https://github.com/one-man-wolf-pack/Rezultat/commit/5a42e38c723194a8bdf2757a27ab8463f82ebe1c))
* update post-1.0.0 status, official packages and qualification notes ([e020877](https://github.com/one-man-wolf-pack/Rezultat/commit/e020877ccff30d00cdb33275873c88c5b91ddce7))


### Code Refactoring

* **core:** name the Validation collection selector guard with nameof and pin both guard texts ([272d8b9](https://github.com/one-man-wolf-pack/Rezultat/commit/272d8b9c4680a05e0e4fa2666ee452edbf76135a))

## 1.0.0 (2026-11-07)


### Features

* **analyzers:** add Rezultat.Analyzers with RZT0001 for discarded outcomes ([7e822cc](https://github.com/one-man-wolf-pack/Rezultat/commit/7e822ccff18bbf0162d1b19b66b709eeea258dfe))
* **core:** add Maybe and explicit nullable adaptation ([4b39639](https://github.com/one-man-wolf-pack/Rezultat/commit/4b39639351b554955013bc5e04af30db9a504fe3))
* **core:** add Maybe composition, collection operations and Result bridges ([71127c6](https://github.com/one-man-wolf-pack/Rezultat/commit/71127c6deccbb882edb6664358d7ab00054e0980))
* **core:** add Presence and Validation carriers with composition ([712898e](https://github.com/one-man-wolf-pack/Rezultat/commit/712898ea6890333b4a01e51316162d8dfacf4182))
* **core:** add ready collection outcomes and opt-in query facade ([2a47149](https://github.com/one-man-wolf-pack/Rezultat/commit/2a47149238ea84a0bb69d31586761858470527a0))
* **core:** add Result and Unit carriers ([c5c7bb8](https://github.com/one-man-wolf-pack/Rezultat/commit/c5c7bb8bf3a7fd5d051be020ced4c2a2e3b37b52))
* **core:** add Result composition and Traverse ([33d75ab](https://github.com/one-man-wolf-pack/Rezultat/commit/33d75abfa7da2a0268276f2975de01a7679357f6))
* **core:** add scalar carrier operations and Result/Validation bridges ([a7f523f](https://github.com/one-man-wolf-pack/Rezultat/commit/a7f523fe1defa1799fa94bfba4946a024515e47a))
* **core:** move BCL collection extensions to Rezultat.Collections ([c55715e](https://github.com/one-man-wolf-pack/Rezultat/commit/c55715ed63e1d9cf82643b9d3df3b1cafe5f20b6))
* **delivery:** bind issued packages to their source commit and hashes ([f081d49](https://github.com/one-man-wolf-pack/Rezultat/commit/f081d49e98ab7193b9ae29f1de3fc081dc1a71c7))
* **delivery:** publish immutable local package releases ([37ddf68](https://github.com/one-man-wolf-pack/Rezultat/commit/37ddf68eb3c4ad95cf8e24b6ee686b2f6f90d2c3))
* **delivery:** publish the analyzer-only package to the local feed ([9b51f17](https://github.com/one-man-wolf-pack/Rezultat/commit/9b51f172866bc11a1ebd1ee515847bddda455f2c))
* **delivery:** publish the assertions package to the local feed ([8b4f7d4](https://github.com/one-man-wolf-pack/Rezultat/commit/8b4f7d4f39eccde9080fcccef76d5136314b76ef))
* **release:** prepare the stable 1.0.0 line with source-bound releases ([14eed40](https://github.com/one-man-wolf-pack/Rezultat/commit/14eed40e17db1a2cb5d008117970f81faffbab67))
* **testing:** add includePayload overloads that keep data out of failures ([2ee10eb](https://github.com/one-man-wolf-pack/Rezultat/commit/2ee10ebd7d0dd0fbdbd3897a6fd0a325f6ba0242))
* **testing:** add Maybe assertions and consumer examples on private 0.8.4 ([51d40c9](https://github.com/one-man-wolf-pack/Rezultat/commit/51d40c9ff4ae751bd6df44c5ac5861c12a8fb9ea))
* **testing:** add Rezultat.Testing.Xunit extracting assertions ([ed7ec98](https://github.com/one-man-wolf-pack/Rezultat/commit/ed7ec987bfa8bdcfca674de0f9e073a814db6ca6))


### Bug Fixes

* **testing:** describe Maybe assertions in the Rezultat.Testing.Xunit package metadata ([53983f6](https://github.com/one-man-wolf-pack/Rezultat/commit/53983f6f66e7ac5a525c7b16a038faad110bdfd5))


### Documentation

* add agent-built development manifesto ([0ea68ae](https://github.com/one-man-wolf-pack/Rezultat/commit/0ea68aea7855e733a52369a8c896693b03f1169d))
* **analyzers:** name the issued 0.8.0 and mark 1.0.0 as planned ([41065a3](https://github.com/one-man-wolf-pack/Rezultat/commit/41065a3a69aa1015d81f59d59d69f7584e9ba685))
* **core:** add safe migration guide and a qualified Shouldly recipe ([83bc579](https://github.com/one-man-wolf-pack/Rezultat/commit/83bc57920f457b1dabcf9b54763af516f3b49285))
* **core:** document states, defaults and null and prepare 0.8.1 ([43eee9f](https://github.com/one-man-wolf-pack/Rezultat/commit/43eee9fc983a7f39efd18fbfd5538a69b71b5159))
* **core:** start the READMEs with a consumer entry and qualify the diamond ([9c3048c](https://github.com/one-man-wolf-pack/Rezultat/commit/9c3048c12218b627993c48bfd4eae279bd0925a2))
* describe the first stable 1.0.0 in the package READMEs ([d717e02](https://github.com/one-man-wolf-pack/Rezultat/commit/d717e020af92fd98a79350e6458b43e172d3bc4d))
* route availability to the release pages and complete the NuGet publishing setup ([3acd888](https://github.com/one-man-wolf-pack/Rezultat/commit/3acd8884e32750dcdc639ba8c9d092e89a945692))
