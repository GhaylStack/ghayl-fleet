# Local Mutrah extract, ODbL 1.0. See docs/integrations/routing.md for coverage and credits.
FROM ghcr.io/project-osrm/osrm-backend@sha256:641770fc71eb46209353a547143b13237bb63bd984cc38ddaa20f6c666bda8dd
WORKDIR /data
COPY mutrah.osm ODbL-1.0.txt ./
RUN echo "a94f1122412d9275aa67dad8014d23a9b8725712be364e8738eacc23585e4985  mutrah.osm" | sha256sum -c - && \
    echo "57778a757711e2ebef95d304e03e6ddf1a5693110d13a151914642344d59fa66  /opt/car.lua" | sha256sum -c - && \
    osrm-extract --threads 1 -p /opt/car.lua mutrah.osm && \
    osrm-partition --threads 1 mutrah.osrm && \
    osrm-customize --threads 1 mutrah.osrm && chmod 0444 mutrah.osrm.*
USER 65534:65534
RUN osrm-routed --algorithm mld --threads 1 --trial=1 /data/mutrah.osrm
CMD ["osrm-routed", "--algorithm", "mld", "--threads", "1", "--ip", "127.0.0.1", "--port", "5000", "--verbosity", "NONE", "/data/mutrah.osrm"]
