FROM valkey/valkey:9.2.1-alpine@sha256:89a978dab433c98ba6dfcd06cb94a8adb57ccc465306d35e4e03bd3ce5083b66 AS valkey-alpine
RUN apk upgrade --no-cache busybox busybox-binsh libcrypto3 libssl3 ssl_client openssl zlib

FROM rustfs/rustfs:1.0.7@sha256:69bd3c4d8d79b74723bfd68c9fbd9085155d4d4b44a5a136d87502f3075cc68c AS rustfs
USER root
RUN apk upgrade --no-cache busybox busybox-binsh libcrypto3 libssl3 ssl_client
USER rustfs

FROM axllent/mailpit:v1.34.1@sha256:1c0beb8db617aa61841cfcbb166529a6c246f606059038e3b0bf08d609fbfb3d AS mailpit
RUN apk upgrade --no-cache busybox busybox-binsh libcrypto3 libssl3 ssl_client

FROM amazon/aws-cli:2.43.2@sha256:a78e90514d530c381797ce712a684c3213a0ef12b984837891041aa35766fd49 AS aws-cli
# AL2023 images are locked to the snapshot used to build the parent.
# Resolve the named security fixes within the same AL2023 release family.
RUN yum -y --releasever=latest update glibc glibc-common glibc-minimal-langpack python3-rpm rpm rpm-build-libs rpm-libs rpm-sign-libs sqlite-libs && yum clean all

FROM dpage/pgadmin4:9.19.0@sha256:3591b3d02910dcd817dec6fcaa681c278ba6966945283dd0ea0042731c330c83 AS pgadmin
USER root
RUN apk upgrade --no-cache busybox busybox-binsh libcrypto3 libssl3 ssl_client krb5-libs
USER 5050

FROM redis/redisinsight:3.10.2@sha256:2c4684628233e6f3aee1d8279b54cd19f420afb64b8ce6d9cc477919c234373d AS redis-insight
USER root
RUN apk upgrade --no-cache busybox busybox-binsh libcrypto3 libssl3 ssl_client
USER node
