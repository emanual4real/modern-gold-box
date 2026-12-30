FROM freepascal/fpc:trunk-trixie-full

# Core container, devcontainer user, and build dependencies.
RUN rm -f /etc/apt/sources.list.d/yarn.list \
    && apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
       ca-certificates wget curl gpg unzip git sudo \
       build-essential coreutils file \
    && rm -rf /var/lib/apt/lists/*

# .NET 10 SDK and runtimes. The FPC image is Debian 13 (trixie), so it
# does not inherit the devcontainers .NET image's preinstalled toolchain.
RUN wget -qO /tmp/packages-microsoft-prod.deb \
       https://packages.microsoft.com/config/debian/13/packages-microsoft-prod.deb \
    && dpkg -i /tmp/packages-microsoft-prod.deb \
    && rm /tmp/packages-microsoft-prod.deb \
    && apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
       dotnet-sdk-10.0 \
       dotnet-runtime-10.0 \
       aspnetcore-runtime-10.0 \
    && rm -rf /var/lib/apt/lists/* \
    && dotnet --list-sdks \
       | grep -qE '^10\.' \
    && dotnet --list-runtimes \
       | grep -qE '^Microsoft\.NETCore\.App 10\.' \
    && fpc -iV

# Host-side compiler and SDL dependencies needed to build DOSBox-X.
RUN apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
       autoconf automake libtool nasm cmake pkg-config \
       libsdl2-dev libsdl2-image-dev libsdl2-mixer-dev \
       libsdl-net1.2-dev libsdl2-net-dev libpcap-dev libslirp-dev \
       libfluidsynth-dev libavdevice-dev libavformat-dev libavcodec-dev \
       libswscale-dev libfreetype6-dev libxkbfile-dev libxrandr-dev \
       libncurses-dev libxtst6 libxi6 libxrender1 \
       libpulse0 pulseaudio-utils \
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

# Python packages for the Pool of Radiance decompilation tools. The versions are
# those in origin source/poolrad-decomp/uv.lock. Trixie refuses system-wide pip
# installs, so they go in a virtual environment that is first on PATH.
RUN python3 -m venv /opt/python-tools \
    && /opt/python-tools/bin/pip install --no-cache-dir \
       capstone==5.0.9 \
       unicorn==2.1.4 \
       pytest==9.1.1 \
       pillow==13.0.0 \
       pyghidra==3.1.0 \
       uv==0.14.0 \
    && /opt/python-tools/bin/python -c 'import capstone, unicorn, pytest, PIL, pyghidra'
ENV PATH="/opt/python-tools/bin:${PATH}"

# Optional reverse-engineering tool: Rizin.
# RUN wget -q https://github.com/rizinorg/rizin/releases/download/v0.9.1/rizin-v0.9.1-static-x86_64.tar.xz \
#        -O /tmp/rizin.tar.xz \
#     && echo "9102249a9f0b6319c5334a2e5cf8d9cc3f2035e1d3def027c41f6a90f647e8cf  /tmp/rizin.tar.xz" \
#        | sha256sum -c - \
#     && mkdir -p /opt/rizin \
#     && tar -xJf /tmp/rizin.tar.xz -C /opt/rizin \
#     && rm /tmp/rizin.tar.xz

# Optional reverse-engineering runtime and tool: Java plus Ghidra.
RUN install -d -m 0755 /etc/apt/keyrings \
    && wget -qO- https://packages.adoptium.net/artifactory/api/gpg/key/public \
       | gpg --dearmor -o /etc/apt/keyrings/adoptium.gpg \
    && chmod a+r /etc/apt/keyrings/adoptium.gpg \
    && echo "deb [signed-by=/etc/apt/keyrings/adoptium.gpg] https://packages.adoptium.net/artifactory/deb focal main" \
       > /etc/apt/sources.list.d/adoptium.list \
    && apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends \
       temurin-25-jdk \
    && wget -q https://github.com/NationalSecurityAgency/ghidra/releases/download/Ghidra_12.2_build/ghidra_12.2_PUBLIC_20261016.zip \
       -O /tmp/ghidra.zip \
    && echo "2c2cd776db3c1f6a097ba418922378ac3649cadd5e844a6f5f088ae628a7be67  /tmp/ghidra.zip" \
       | sha256sum -c - \
    && unzip -q /tmp/ghidra.zip -d /opt \
    && ln -s /opt/ghidra_12.2_PUBLIC/ghidraRun /usr/local/bin/ghidra \
    && rm /tmp/ghidra.zip \
    && rm -rf /var/lib/apt/lists/*
ENV GHIDRA_INSTALL_DIR=/opt/ghidra_12.2_PUBLIC

# Optional agent tooling; place last so it can be removed independently.
RUN wget -qO- https://deb.nodesource.com/setup_26.x | bash - \
    && apt-get update \
    && DEBIAN_FRONTEND=noninteractive apt-get install -y --no-install-recommends nodejs \
    && npm i -g rea-agents \
    && rm -rf /var/lib/apt/lists/*

# ENV PATH="/opt/rizin/bin:${PATH}"
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 \
    DOTNET_NOLOGO=1 \
    NUGET_XMLDOC_MODE=skip

RUN groupadd --gid 1000 vscode \
    && useradd --uid 1000 --gid 1000 \
       --create-home --shell /bin/bash vscode \
    && echo "vscode ALL=(root) NOPASSWD:ALL" \
       > /etc/sudoers.d/vscode \
    && chmod 0440 /etc/sudoers.d/vscode

USER vscode
