FROM mcr.microsoft.com/devcontainers/dotnet:1-10.0-noble

# Core container and build dependencies.
RUN rm -f /etc/apt/sources.list.d/yarn.list \
    && apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
       ca-certificates wget curl gpg unzip git \
       build-essential coreutils file \
    && rm -rf /var/lib/apt/lists/*

# Host-side compiler and SDL dependencies needed to build DOSBox-X.
RUN apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
       autoconf automake libtool nasm cmake pkg-config \
       libsdl2-dev libsdl2-image-dev libsdl2-mixer-dev \
       libsdl-net1.2-dev libsdl2-net-dev libpcap-dev libslirp-dev \
       libfluidsynth-dev libavdevice-dev libavformat-dev libavcodec-dev \
       libswscale-dev libfreetype6-dev libxkbfile-dev libxrandr-dev \
       libncurses-dev libxtst6 libxi6 libxrender1 \
    && rm -rf /var/lib/apt/lists/*

# DOSBox-X v2026.10.01, which runs the historical Turbo Pascal build.
RUN git init /tmp/dosbox-x \
    && git -C /tmp/dosbox-x remote add origin https://github.com/joncampbell123/dosbox-x.git \
    && git -C /tmp/dosbox-x fetch --depth 1 origin b6abbd5980a885f5f310a4088c59a8688d1b116c \
    && git -C /tmp/dosbox-x checkout --detach FETCH_HEAD \
    && cd /tmp/dosbox-x \
    && ./build-debug-sdl2 \
    && make install \
    && test -x /usr/bin/dosbox-x \
    && rm -rf /tmp/dosbox-x

# Useful host-side tools for archive research and converted source scripts.
RUN apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
       python3 python3-pip python3-venv dos2unix hexedit xxd jq \
    && rm -rf /var/lib/apt/lists/*

# Optional reverse-engineering tool: Rizin.
# RUN wget -q https://github.com/rizinorg/rizin/releases/download/v0.9.1/rizin-v0.9.1-static-x86_64.tar.xz \
#        -O /tmp/rizin.tar.xz \
#     && echo "9102249a9f0b6319c5334a2e5cf8d9cc3f2035e1d3def027c41f6a90f647e8cf  /tmp/rizin.tar.xz" \
#        | sha256sum -c - \
#     && mkdir -p /opt/rizin \
#     && tar -xJf /tmp/rizin.tar.xz -C /opt/rizin \
#     && rm /tmp/rizin.tar.xz

# Optional reverse-engineering runtime and tool: Java plus Ghidra.
# RUN install -d -m 0755 /etc/apt/keyrings \
#     && wget -qO- https://packages.adoptium.net/artifactory/api/gpg/key/public \
#        | gpg --dearmor -o /etc/apt/keyrings/adoptium.gpg \
#     && chmod a+r /etc/apt/keyrings/adoptium.gpg \
#     && echo "deb [signed-by=/etc/apt/keyrings/adoptium.gpg] https://packages.adoptium.net/artifactory/deb focal main" \
#        > /etc/apt/sources.list.d/adoptium.list \
#     && apt-get update \
#     && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
#        temurin-25-jdk \
#     && wget -q https://github.com/NationalSecurityAgency/ghidra/releases/download/Ghidra_12.2_build/ghidra_12.2_PUBLIC_20261016.zip \
#        -O /tmp/ghidra.zip \
#     && echo "2c2cd776db3c1f6a097ba418922378ac3649cadd5e844a6f5f088ae628a7be67  /tmp/ghidra.zip" \
#        | sha256sum -c - \
#     && unzip -q /tmp/ghidra.zip -d /opt \
#     && ln -s /opt/ghidra_12.2_PUBLIC/ghidraRun /usr/local/bin/ghidra \
#     && rm /tmp/ghidra.zip \
#     && rm -rf /var/lib/apt/lists/*

# Optional agent tooling; place last so it can be removed independently.
# RUN wget -qO- https://deb.nodesource.com/setup_26.x | bash - \
#     && apt-get update \
#     && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends nodejs \
#     && npm i -g rea-agents \
#     && rm -rf /var/lib/apt/lists/*

# ENV PATH="/opt/rizin/bin:${PATH}"
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    NUGET_XMLDOC_MODE=skip

USER vscode