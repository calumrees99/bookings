# Claude Code with everything scripts/check.sh needs. Linux x64 only, like scripts/install-tools.sh.
# Built from the root of the repository. See compose.yaml.
FROM mcr.microsoft.com/dotnet/sdk:10.0@sha256:75e4e163eab3277548a21815b44d3ac4aef3ecfd86150ab7543ba9074555dc2e

RUN apt-get update \
    && apt-get install --yes --no-install-recommends jq less pipx ripgrep unzip \
    && rm -rf /var/lib/apt/lists/*

COPY scripts/install-tools.sh /tmp/install-tools.sh
RUN PIPX_HOME=/opt/pipx PIPX_BIN_DIR=/usr/local/bin bash /tmp/install-tools.sh /usr/local/bin \
    && rm /tmp/install-tools.sh

# To update either tool, change its version and its SHA-256 checksum together.
ARG CLAUDE_VERSION=2.1.352
ARG CLAUDE_SHA256=aa6c5fe617c96991641336efaa28c37f302a8cd4ea30b7b2c1fae20c0932b2b6
ARG GH_VERSION=2.108.0
ARG GH_SHA256=09e70fd99387e52be0194131aafbac111d3404970ccc0a936f77654bba5f691e
RUN cd /tmp \
    && curl --fail --silent --show-error --location --retry 3 --output claude.tgz \
        "https://registry.npmjs.org/@anthropic-ai/claude-code-linux-x64/-/claude-code-linux-x64-${CLAUDE_VERSION}.tgz" \
    && curl --fail --silent --show-error --location --retry 3 --output gh.tgz \
        "https://github.com/cli/cli/releases/download/v${GH_VERSION}/gh_${GH_VERSION}_linux_amd64.tar.gz" \
    && echo "${CLAUDE_SHA256}  claude.tgz" | sha256sum --check --quiet \
    && echo "${GH_SHA256}  gh.tgz" | sha256sum --check --quiet \
    && tar --extract --gzip --file claude.tgz --directory /usr/local/bin --strip-components 1 package/claude \
    && mkdir -p /usr/local/lib/gh \
    && tar --extract --gzip --file gh.tgz --directory /usr/local/lib/gh --strip-components 2 "gh_${GH_VERSION}_linux_amd64/bin/gh" \
    && rm claude.tgz gh.tgz

COPY --chmod=755 containers/claude/github-token.sh /usr/local/bin/github-token
COPY --chmod=755 containers/claude/gh.sh /usr/local/bin/gh
COPY --chmod=755 containers/claude/auto-merge.sh /usr/local/bin/auto-merge
COPY --chmod=755 containers/claude/start.sh /usr/local/bin/start
COPY --chmod=755 containers/claude/worker.sh /usr/local/bin/worker
COPY --chmod=755 containers/claude/prove-identity.sh /usr/local/bin/prove-identity

# Docker gives a new volume the owner of the folder it covers.
RUN git config --system credential.https://github.com.helper \
        '!f() { test "$1" = get && echo username=x-access-token && echo "password=$(cat /run/github-token/token)"; }; f' \
    && install --directory --owner=app --group=app --mode=700 \
        /var/lib/github-key /run/github-token /var/lib/worker /workspace /home/app/.claude

ENV CLAUDE_CONFIG_DIR=/home/app/.claude DISABLE_AUTOUPDATER=1
USER app
WORKDIR /workspace
CMD ["claude"]
