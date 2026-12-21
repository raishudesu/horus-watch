Here's a comprehensive project prompt you can use with **Cursor, OpenCode, Claude Code, or another AI coding agent**. It captures the current vision for HORUS and gives the agent enough context to help design and build the platform without prematurely overengineering it.

# HORUS — AI-Powered Digital Threat Intelligence & Investigation Platform

## Project Overview

Build **HORUS**, an independent, browser-based AI-powered digital threat intelligence and scam investigation platform designed initially for the Philippines.

HORUS is inspired by Horus, the ancient Egyptian deity associated with protection, vigilance, and rightful order. Its identity is that of a watchful guardian that helps people identify deception, investigate suspicious communications, and protect themselves from digital fraud.

**Brand identity:** The Watchful Guardian\
**Tagline:** See through deception. Protect what matters.

HORUS aims to become a one-stop investigation platform for potential scams across multiple digital communication channels, including phone calls, SMS, email, websites, social media, messaging platforms, and suspicious payment requests.

The platform will initially operate independently, collecting and analyzing its own intelligence data before potentially establishing partnerships or providing controlled intelligence access to government agencies and other relevant institutions in the future.

## Core Vision

HORUS should not be just another scam-number lookup website or AI chatbot.

It should function as an AI-powered investigation workstation where users can submit suspicious communications, investigate indicators, discover related incidents, and understand why something may be fraudulent.

The platform should combine:

- Small language model inference.
- Deterministic security and validation rules.
- Threat intelligence collection.
- Entity extraction and correlation.
- Historical investigation records.
- Similarity and pattern detection.
- Evidence-based risk assessment.
- Human-reviewed intelligence.

The AI should act as an investigator and analytical assistant, not an unquestionable authority. Every finding should be traceable to supporting evidence.

## Target Users

Initially, HORUS will be developed as an independent platform with a limited user base.

The architecture should eventually support public registration and community-driven submissions, but the first version should prioritize the investigation workflow and intelligence infrastructure.

## Supported Investigation Channels

Design the platform to support multiple channels through a modular architecture.

### 1. Phone Calls

- Suspicious phone number investigation.
- Reported caller identity and claimed organization.
- Community-reported call experiences.
- Repeated scam patterns associated with phone numbers.
- Caller ID spoofing awareness.

### 2. SMS

- Suspicious message analysis.
- Sender ID and phone number extraction.
- Phishing and malicious URL detection.
- Bank, government, and organization impersonation.
- Social engineering and urgency detection.

### 3. Email

- Email content analysis.
- Sender and reply-to address inspection.
- Domain reputation.
- Email header analysis.
- Suspicious attachments and links.
- Spoofing and impersonation indicators.

### 4. Websites and URLs

- URL and domain inspection.
- Lookalike domain detection.
- Brand impersonation.
- Redirect analysis.
- Known malicious domain intelligence.
- Suspicious website content analysis.

### 5. Social Media and Messaging

- Suspicious profiles and accounts.
- Marketplace scams.
- Impersonation attempts.
- Suspicious messages and payment requests.
- Related reported incidents.

### 6. Financial and Payment Indicators

- Reported bank account identifiers.
- E-wallet identifiers.
- Suspicious payment requests.
- Repeated identifiers associated with reported incidents.

Support these channels progressively. Do not attempt to implement every integration in the initial release.

## AI Investigation Engine

The AI investigation engine is the central feature of HORUS.

Use a small language model hosted on a separate VPS rather than depending entirely on expensive third-party AI APIs.

### Initial Model Direction

- Start with Qwen3 4B or another suitable small open-weight model.
- Run inference using Ollama or llama.cpp.
- Expose inference through a private, authenticated API.
- Keep the model provider configurable so other models can be introduced later.

### AI Responsibilities

1. **Classification**
   - Identify possible scam categories.
   - Classify phishing, impersonation, investment fraud, fake promotions, account takeover attempts, and other suspicious activities.
2. **Entity Extraction**
   - Extract phone numbers, email addresses, domains, URLs, organization names, bank names, e-wallet identifiers, and other relevant entities.
3. **Pattern Recognition**
   - Identify social engineering tactics.
   - Detect urgency, threats, impersonation, credential requests, and suspicious payment instructions.
   - Recognize similar message templates.
4. **Similarity Analysis**
   - Identify previously reported incidents with similar content.
   - Find related indicators and possible recurring campaigns.
5. **Evidence Interpretation**
   - Explain why a communication is suspicious.
   - Distinguish confirmed facts from model-generated hypotheses.
   - Identify missing information needed for further investigation.
6. **Investigation Reporting**
   - Generate structured findings.
   - Explain risk assessments.
   - Recommend appropriate next steps.
   - Provide references to supporting evidence.

### Important AI Principles

- Never fabricate intelligence or investigation evidence.
- Never classify an identifier as legitimate merely because it has no previous reports.
- Clearly distinguish confirmed evidence, suspicious indicators, and unverified hypotheses.
- Do not treat AI confidence as a calibrated probability of fraud.
- Do not automatically label individuals as criminals.
- Preserve source attribution and timestamps.
- Require deterministic verification for claims that can be independently checked.
- Allow human review and correction of AI-generated findings.

## Investigation Architecture

Implement a hybrid investigation pipeline:

1. **Evidence Ingestion:** Receive submitted messages, URLs, screenshots, email files, and manual reports.
2. **Normalization:** Extract and standardize identifiers and metadata.
3. **Deterministic Analysis:** Perform parsing, validation, domain checks, and known-indicator lookups.
4. **Threat Intelligence Retrieval:** Search existing reports and external intelligence sources.
5. **AI Analysis:** Send relevant evidence and context to the small language model.
6. **Correlation:** Identify relationships between indicators and historical incidents.
7. **Risk Assessment:** Combine deterministic findings, historical evidence, and AI interpretation.
8. **Persistence:** Store investigations, extracted entities, evidence, and relationships.
9. **Presentation:** Generate an understandable investigation report.

## Proposed Web Application Modules

### Dashboard

- Investigation statistics.
- Recent investigations.
- Emerging scam patterns.
- Frequently reported indicators.
- Threat activity trends.

### Investigation Workspace

The primary application interface.

Provide a workspace where users can:

- Submit suspicious content.
- Select an investigation channel.
- Upload supporting evidence.
- Trigger AI analysis.
- Inspect extracted entities.
- Review findings and risk assessments.
- Discover related investigations.
- Save and organize investigation cases.

The interface should feel like a professional intelligence analyst workstation rather than a generic chatbot.

### Intelligence Database

A searchable repository of:

- Phone numbers.
- Email addresses.
- Domains and URLs.
- Organization impersonation attempts.
- Payment identifiers.
- Scam message patterns.
- Historical incident reports.

### Cases

Allow related investigations to be grouped into cases or potential scam campaigns.

For example, several reports involving different phone numbers but similar message templates and phishing domains could be connected into a possible coordinated campaign.

### Threat Monitoring

- Newly reported suspicious indicators.
- Frequently recurring scam patterns.
- Changes in indicator reputation.
- Emerging threats and activity trends.

### AI Lab

Provide administrative tools for:

- Model configuration.
- Prompt and instruction management.
- Model testing.
- Analysis logs.
- Evaluation datasets.
- Classification accuracy and false-positive monitoring.

## Technical Architecture

Use a modular architecture that is practical for a small-budget independent project.

### Frontend

- Next.js App Router.
- TypeScript with strict mode.
- Tailwind CSS.
- shadcn/ui.
- Responsive browser-based interface.

### Application Backend

Initially use Next.js API routes or a dedicated backend if justified.

Keep business logic separated from presentation and model inference.

### Database

- PostgreSQL.
- Supabase initially, using its free tier where practical.
- pgvector for semantic similarity and embedding-based retrieval.

### AI Infrastructure

A separate, independently hosted VPS.

Initial configuration:

- Ubuntu Server.
- Docker.
- Ollama or llama.cpp.
- Qwen3 4B quantized model.
- Private authenticated inference API.

The application backend should communicate with the AI VPS. Never expose the model server directly to unauthenticated public traffic.

### Background Processing

Use background workers for operations that may take longer:

- URL inspection.
- Email analysis.
- Screenshot OCR.
- Embedding generation.
- Intelligence enrichment.
- Investigation correlation.

Choose lightweight infrastructure appropriate to the initial workload.

### File Storage

Use Supabase Storage or an S3-compatible service for evidence attachments.

## Data Architecture Principles

Design the database around the distinction between:

**Investigations**

- Individual investigation sessions.
- Original submission metadata.
- Analysis results.
- User notes.
- Investigation timestamps.

**Indicators**

- Phone numbers.
- Domains.
- URLs.
- Email addresses.
- Payment identifiers.
- Organization references.

**Evidence**

- Original messages and attachments.
- Extracted text.
- External intelligence references.
- Supporting findings.
- Evidence provenance.

**Relationships**

- Indicators associated with investigations.
- Related reports.
- Possible scam campaigns.
- Shared patterns.

**Intelligence Reports**

- Community reports.
- Internal findings.
- Verification status.
- Source reliability.
- Review history.

Do not automatically expose original submissions publicly.

Private investigation evidence must be separated from appropriately redacted and reviewed shared intelligence.

## Security and Privacy

Security and responsible handling of user-submitted data are core requirements.

Implement:

- Authentication and authorization.
- Secure API communication.
- Input validation and sanitization.
- Rate limiting.
- Private AI inference endpoints.
- Secure evidence storage.
- Access control.
- Audit logs.
- Data retention policies.
- Consent and privacy controls.
- Redaction of unnecessary personal information.
- Reporting and correction mechanisms for inaccurate intelligence.

Treat submitted messages, websites, and attachments as untrusted data. Prevent prompt injection from submitted content from overriding system instructions or authorizing unintended tool actions.

Consider applicable Philippine data protection requirements, including the Data Privacy Act of 2012.

## Development Philosophy

This is an independent project developed with a limited budget.

Prioritize:

- Free and open-source technologies.
- Self-hosted AI inference.
- Small and efficient models.
- Reusable components.
- Modular channel integrations.
- Simple deployment.
- Minimal infrastructure expenses.
- Maintainable code.
- Incremental implementation.

Avoid premature microservices, unnecessary infrastructure, and expensive AI APIs.

Do not implement features simply because they are listed in the long-term vision. Build a working investigation workflow first.

## Initial MVP Scope

The first usable version should include:

1. HORUS branding and application shell.
2. Browser-based dashboard.
3. Investigation workspace.
4. SMS, email text, and URL submissions.
5. Remote small-model inference.
6. Structured AI analysis results.
7. Entity extraction.
8. PostgreSQL persistence.
9. Investigation history.
10. Search for previous investigations.
11. Basic similarity detection.
12. Evidence-based risk assessment.

Phone call monitoring, automatic SMS interception, social media integrations, public user registration, large-scale community reporting, and government integrations should be deferred.

## Expected Initial Deliverables

Before implementing the full system:

1. Propose the overall architecture.
2. Identify the main application modules.
3. Design the initial database schema.
4. Define the AI inference API contract.
5. Define structured investigation input and output schemas.
6. Propose the MVP development milestones.
7. Identify security and privacy considerations.
8. Estimate infrastructure requirements and recurring costs.

After establishing the architecture, implement the MVP incrementally.

## Product Identity

**HORUS**

_The Watchful Guardian_

\*_See through deception. Protect what matters._

An independent intelligence platform using artificial intelligence, evidence analysis, and community intelligence to help people recognize and investigate digital fraud.

The ultimate goal is to build a Philippine-focused threat intelligence ecosystem that can eventually help individuals, communities, and institutions better understand and respond to digital scams.

## **My recommendation before implementation**

I would give your coding agent this prompt first as the **project vision and architectural baseline**, rather than asking it to generate the entire application immediately.

Then work through these milestones:

1. Architecture and database design.
2. UI prototype and HORUS visual identity.
3. Remote AI inference integration.
4. Investigation pipeline.
5. Intelligence database and correlation.
6. Security and deployment.

One particularly important decision is to establish a strict JSON contract between HORUS and its AI model early. That will make it much easier to replace or fine-tune the model later without rebuilding the application.
